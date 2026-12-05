#!/usr/bin/env python3
"""Extract every table of a GliderScore Jet export into deterministic JSON fixtures.

Usage:
    python3 extract.py <export-file> [--recovered-texts PATH] [--out DIR] [--slug NAME]

Each record's own field count sizes its null bitmap, so exports whose tables had
columns deleted (the NZContests.mdb master) keep their nulls and Booleans. --plain
uses the pinned access_parser 0.0.6 reader instead.

See README.md (same directory) for the full contract, including the NZ-master
caveat.
"""

import argparse
import hashlib
import json
import math
import sys
from collections import Counter
from datetime import date, datetime, time
from decimal import Decimal
from pathlib import Path
from types import SimpleNamespace

from access_parser import AccessParser
from access_parser import utils as apu

# ---------------------------------------------------------------------------
# Tolerant parsing (default ON; --plain restores the pinned library's reader).
#
# Each record's own field count sizes its null bitmap (access_parser 0.0.6 uses
# the live column count, one byte short on tables with deleted columns). The
# replacement _parse_row is identical on a clean export.
#
# The library additionally drops Comps' 12 variable-length Text columns on the
# NZ master. They are not restorable from within access_parser; when
# --recovered-texts points at the byte-validated recovery JSON they are
# ingested into the Comps payload and a field-provenance sibling file is
# emitted.
# ---------------------------------------------------------------------------

RECOVERED_TARGET_TABLE = "Comps"

TOLERANT_STATE = {"enabled": False}


def warn(message):
    print(f"extract.py: WARNING: {message}", file=sys.stderr)


def _install_tolerant_parser_patch():
    """Monkeypatch AccessTable._parse_row, and only that."""
    import logging
    import struct

    import access_parser.access_parser as ap

    logging.getLogger("access_parser").setLevel(logging.ERROR)

    library_parse_variable = ap.AccessTable._parse_dynamic_length_data

    def parse_variable_by_column_slot(self, original_record, metadata, columns, null_table):
        # A record keeps a slot for every deleted variable column, so a column's own
        # number picks its slot; its position among the live columns does not.
        offsets = metadata.variable_length_field_offsets
        for index, column in columns.items():
            slot = column.variable_column_number
            if slot >= len(offsets):
                # The record predates the column.
                self.parsed_table[column.col_name_str].append(None)
                continue
            end = offsets[slot + 1] if slot + 1 < len(offsets) else metadata.var_len_count
            one_slot = SimpleNamespace(variable_length_field_offsets=[offsets[slot]], var_len_count=end)
            library_parse_variable(self, original_record, one_slot, {index: column}, null_table)

    def parse_row_with_record_field_count(self, record):
        original_record = record
        reverse_record = record[::-1]
        field_count = struct.unpack_from("h" if self.version > 3 else "b", record)[0]
        library_null_len = (self.table_header.column_count + 7) // 8
        null_table_len = (max(field_count, self.table_header.column_count) + 7) // 8
        if not null_table_len or null_table_len >= len(original_record):
            ap.LOGGER.error(f"Failed to parse null table column count {self.table_header.column_count}")
            return
        bitmap = record[-null_table_len:]
        null_table = [((bitmap[i // 8]) & (1 << (i % 8))) != 0 for i in range(len(bitmap) * 8)]
        record = record[2:] if self.version > 3 else record[1:]

        variable_columns = {}
        for index, column in self.columns.items():
            if not column.column_flags.fixed_length:
                variable_columns[index] = column
                continue
            self._parse_fixed_length_data(record, column, null_table)
        if variable_columns:
            variable_columns = dict(sorted(variable_columns.items()))
            metadata = self._parse_dynamic_length_records_metadata(reverse_record, original_record, library_null_len)
            if not metadata:
                return
            if not metadata.variable_length_field_offsets:
                return
            if self.version > 3:
                parse_variable_by_column_slot(self, original_record, metadata, variable_columns, null_table)
            else:
                # Jet 3 jump tables are indexed by position, which only the library tracks.
                self._parse_dynamic_length_data(original_record, metadata, variable_columns, null_table)

    ap.AccessTable._parse_row = parse_row_with_record_field_count
    TOLERANT_STATE["enabled"] = True


def load_recovered_texts(path):
    """Load and structurally verify the byte-validated Comps recovery JSON."""
    evidence_path = Path(path)
    if not evidence_path.is_file():
        raise SystemExit(f"extract.py: no such recovered-texts file: {evidence_path}")
    try:
        doc = json.loads(evidence_path.read_text(encoding="utf-8"))
    except (json.JSONDecodeError, UnicodeDecodeError) as exc:
        raise SystemExit(f"extract.py: recovered-texts file unreadable: {exc}")

    if not isinstance(doc, dict):
        raise SystemExit("extract.py: recovered-texts root must be a JSON object")
    for key in ("recordsRecovered", "recordsExpected", "slotToColumn"):
        if key not in doc:
            raise SystemExit(f"extract.py: recovered-texts missing {key!r}")
    cracks = doc.get("crackFailures")
    if cracks:
        raise SystemExit(
            f"extract.py: recovered-texts reports {len(cracks)} crack failure(s); "
            "refusing to ingest partially-cracked evidence"
        )
    recovered_n, expected_n = doc["recordsRecovered"], doc["recordsExpected"]
    if not isinstance(recovered_n, int) or not isinstance(expected_n, int):
        raise SystemExit("extract.py: recordsRecovered/recordsExpected must be integers")
    if recovered_n != expected_n or recovered_n != len(doc.get("comps") or {}):
        raise SystemExit(
            f"extract.py: recovery coverage inconsistent (recovered={recovered_n}, "
            f"expected={expected_n}, records={len(doc.get('comps') or {})})"
        )

    records = doc.get("comps")
    if not isinstance(records, dict) or not records:
        raise SystemExit("extract.py: recovered-texts 'comps' must be a non-empty object")

    slot_map = doc["slotToColumn"]
    if not isinstance(slot_map, dict) or not slot_map:
        raise SystemExit("extract.py: recovered-texts 'slotToColumn' must be a non-empty object")
    try:
        column_names = [
            slot_map[str(slot)]
            for slot in sorted(int(slot) for slot in slot_map)
        ]
    except (KeyError, ValueError) as exc:
        raise SystemExit(f"extract.py: recovered-texts slotToColumn malformed: {exc}")
    if len(set(column_names)) != len(column_names):
        raise SystemExit("extract.py: recovered-texts slotToColumn has duplicate columns")

    anomalies = {
        entry.get("compNo")
        for entry in doc.get("anomalies") or []
        if isinstance(entry, dict)
    }
    digest = hashlib.sha256(evidence_path.read_bytes()).hexdigest()
    return {
        "records": records,
        "column_names": column_names,
        "anomalies": anomalies,
        "method": doc.get("method"),
        "evidence_path": str(evidence_path),
        "evidence_sha256": digest,
    }


def merge_recovered_texts(schema, rows, definitions, definition_order, recovery):
    """Merge the recovered variable-length Text columns into the Comps payload.

    Per-row verification is anchored on the row's own CompNo; any
    unverifiable identity or structurally-broken matched record fails the run
    hard. Rows whose recovery is absent or flagged untrusted stay nulls and
    warn. Returns (schema, rows, provenance).
    """
    table = RECOVERED_TARGET_TABLE
    records = recovery["records"]
    columns = recovery["column_names"]

    for name in columns:
        if name not in definitions:
            raise SystemExit(
                f"extract.py: recovered column {name!r} has no {table} table-definition entry"
            )
        if definitions[name] != apu.TYPE_TEXT:
            raise SystemExit(
                f"extract.py: recovered column {name!r} is not declared Jet Text in {table}"
            )

    merged_per_column = Counter()
    null_rows_per_column = Counter()
    untrusted_rows = []
    uncovered_rows = []

    for index, row in enumerate(rows):
        comp_no = row.get("CompNo")
        if not isinstance(comp_no, int):
            raise SystemExit(
                f"extract.py: {table} row {index} carries no usable CompNo "
                f"({comp_no!r}); recovered texts cannot be verified per-row"
            )
        record = records.get(str(comp_no))
        if record is None:
            uncovered_rows.append(comp_no)
            for name in columns:
                null_rows_per_column[name] += 1
            continue
        if not isinstance(record, dict):
            raise SystemExit(
                f"extract.py: recovered record for CompNo {comp_no} is not a JSON object"
            )
        flags = record.get("_flags")
        trusted = isinstance(flags, dict) and flags.get("varTextTrusted") is True
        contaminated = comp_no in recovery["anomalies"]
        if not trusted or contaminated:
            why = (
                "flagged contaminated upstream"
                if contaminated
                else "varTextTrusted is not true"
            )
            untrusted_rows.append((comp_no, why))
            for name in columns:
                null_rows_per_column[name] += 1
            continue
        for name in columns:
            if name not in record:
                raise SystemExit(
                    f"extract.py: recovered record for CompNo {comp_no} is "
                    f"missing column {name!r}"
                )
            value = record[name]
            if not isinstance(value, str):
                raise SystemExit(
                    f"extract.py: recovered value for CompNo {comp_no} "
                    f"{name!r} is not a string ({type(value).__name__})"
                )
            row[name] = value
            merged_per_column[name] += 1

    all_names = list(dict.fromkeys(list(schema.keys()) + columns))
    unknown = [name for name in all_names if name not in definition_order]
    if unknown:
        raise SystemExit(
            f"extract.py: {table} column(s) missing from table-definition "
            f"order: {unknown}"
        )
    final_schema = {}
    for name in definition_order:
        if name in schema:
            final_schema[name] = schema[name]
        elif name in columns:
            final_schema[name] = type_name(definitions[name])
    final_rows = [{name: row.get(name) for name in definition_order} for row in rows]

    provenance = {
        "targetTable": table,
        "columns": {
            name: {
                "sourceKind": "master-db-recovered-var-text",
                "method": "ingested, byte-validated upstream",
                "varTextTrusted": null_rows_per_column[name] == 0,
                "jetType": type_name(definitions[name]),
                "rowsMerged": merged_per_column[name],
                "rowsNull": null_rows_per_column[name],
            }
            for name in columns
        },
    }
    if uncovered_rows:
        provenance["rowsWithoutRecovery"] = uncovered_rows
        warn(
            f"{table}: no recovered record for CompNo(s) {uncovered_rows}; "
            "their recovered columns stay null"
        )
    if untrusted_rows:
        provenance["rowsNotTrusted"] = [
            {"CompNo": comp, "why": why} for comp, why in untrusted_rows
        ]
        warn(
            f"{table}: recovery for CompNo(s) "
            f"{[comp for comp, _ in untrusted_rows]} not trusted ({why}); "
            "their recovered columns stay null"
        )
    provenance["evidenceFile"] = recovery["evidence_path"]
    provenance["evidenceSha256"] = recovery["evidence_sha256"]
    provenance["upstreamCrackMethod"] = recovery["method"]
    provenance["rowsMergedAny"] = max(merged_per_column.values(), default=0)
    return final_schema, final_rows, provenance


TYPE_NAMES = {
    apu.TYPE_BOOLEAN: "Boolean",
    apu.TYPE_INT8: "Byte",
    apu.TYPE_INT16: "Integer",
    apu.TYPE_INT32: "Long",
    apu.TYPE_MONEY: "Currency",
    apu.TYPE_FLOAT32: "Single",
    apu.TYPE_FLOAT64: "Double",
    apu.TYPE_DATETIME: "DateTime",
    apu.TYPE_BINARY: "Binary",
    apu.TYPE_TEXT: "Text",
    apu.TYPE_OLE: "OLE",
    apu.TYPE_MEMO: "Memo",
    apu.TYPE_GUID: "GUID",
    apu.TYPE_96_bit_17_BYTES: "Numeric",
    apu.TYPE_COMPLEX: "Complex",
}


def type_name(code):
    try:
        return TYPE_NAMES[code]
    except KeyError:
        raise SystemExit(f"extract.py: unknown Jet column type code {code!r}; extend TYPE_NAMES")


def encode(value):
    if value is None:
        return None
    if isinstance(value, bool):
        return value
    if isinstance(value, int):
        return value
    if isinstance(value, float):
        if math.isnan(value) or math.isinf(value):
            return {"$float": repr(value)}
        return value
    if isinstance(value, str):
        return value
    if isinstance(value, (bytes, bytearray, memoryview)):
        return {"$bytes": bytes(value).hex()}
    if isinstance(value, datetime):
        return {"$datetime": value.isoformat(sep=" ")}
    if isinstance(value, date):
        return {"$date": value.isoformat()}
    if isinstance(value, time):
        return {"$time": value.isoformat()}
    if isinstance(value, Decimal):
        return {"$decimal": str(value)}
    raise SystemExit(f"extract.py: no JSON encoding for value {value!r} of type {type(value).__name__}")


RECOVERY_PROVENANCE = {}


def extract_table(db, table_name, recovery=None):
    table = db.get_table(table_name)
    if table is None:
        raise SystemExit(f"extract.py: library could not open table {table_name!r}")
    definitions = {}
    definition_order = []
    for _, column in sorted(table.columns.items()):
        name = column.col_name_str
        if name in definitions:
            raise SystemExit(f"extract.py: duplicate column name {name!r} in table {table_name!r}")
        definitions[name] = column.type
        definition_order.append(name)

    data = db.parse_table(table_name)
    columns = list(data.keys())
    if not columns:
        raise SystemExit(f"extract.py: library returned no columns for table {table_name!r}")

    first = data[columns[0]]
    row_count = len(first) if isinstance(first, list) else 0
    for column in columns:
        values = data[column]
        if not isinstance(values, list):
            continue
        if len(values) != row_count:
            raise SystemExit(
                f"extract.py: ragged table {table_name!r}: column {column!r} has "
                f"{len(values)} rows, expected {row_count}"
            )

    schema = {}
    for column in columns:
        if column not in definitions:
            raise SystemExit(
                f"extract.py: parsed column {column!r} of {table_name!r} has no table-definition entry"
            )
        schema[column] = type_name(definitions[column])

    rows = [
        {column: encode(data[column][row]) for column in columns}
        for row in range(row_count)
    ]

    if recovery is not None and table_name == RECOVERED_TARGET_TABLE:
        schema, rows, provenance = merge_recovered_texts(
            schema, rows, definitions, definition_order, recovery
        )
        RECOVERY_PROVENANCE[table_name] = provenance

    return {"schema": schema, "rows": rows}


def main(argv=None):
    parser = argparse.ArgumentParser(
        description="Extract a GliderScore Jet (.mdb) export to one JSON file per table."
    )
    parser.add_argument("export_file", help="path to the GliderScore export file")
    parser.add_argument("--out", default=".", help="output root directory (default: current directory)")
    parser.add_argument("--slug", default=None, help="fixture slug (default: input filename stem)")
    parser.add_argument(
        "--tolerant",
        action="store_true",
        help="accepted for existing commands; tolerant parsing is already the default",
    )
    parser.add_argument(
        "--plain",
        action="store_true",
        help=(
            "use access_parser 0.0.6's own reader, which sizes each null bitmap "
            "from the live column count and so misreads nulls and Booleans on "
            "tables with deleted columns"
        ),
    )
    parser.add_argument(
        "--recovered-texts",
        default=None,
        metavar="PATH",
        help=(
            "ingest the byte-validated recovered "
            "variable-length Text columns from a comps-var-columns.json-style "
            "file into the Comps table and emit comps-field-provenance.json"
        ),
    )
    args = parser.parse_args(argv)

    if args.plain and args.tolerant:
        raise SystemExit("extract.py: --plain and --tolerant are mutually exclusive")
    if args.recovered_texts is not None and args.plain:
        raise SystemExit("extract.py: --recovered-texts cannot be combined with --plain")

    source = Path(args.export_file)
    if not source.is_file():
        raise SystemExit(f"extract.py: no such file: {source}")
    slug = args.slug if args.slug is not None else source.stem
    out_dir = Path(args.out) / slug / "extract"
    out_dir.mkdir(parents=True, exist_ok=True)

    if not args.plain:
        _install_tolerant_parser_patch()
    recovery = load_recovered_texts(args.recovered_texts) if args.recovered_texts else None

    db = AccessParser(str(source))
    tables = sorted(db.catalog.keys())

    total_rows = 0
    merged_provenance = None
    for table_name in tables:
        payload = extract_table(db, table_name, recovery=recovery)
        total_rows += len(payload["rows"])
        target = out_dir / f"{table_name}.json"
        text = json.dumps(payload, indent=2, ensure_ascii=False, allow_nan=False) + "\n"
        target.write_text(text, encoding="utf-8")
        print(f"{target}: schema={len(payload['schema'])} rows={len(payload['rows'])}")
        if recovery is not None and table_name == RECOVERED_TARGET_TABLE:
            merged_provenance = RECOVERY_PROVENANCE.get(table_name)
            provenance_target = out_dir / "comps-field-provenance.json"
            provenance_text = (
                json.dumps(merged_provenance, indent=2, ensure_ascii=False, allow_nan=False) + "\n"
            )
            provenance_target.write_text(provenance_text, encoding="utf-8")
            print(f"{provenance_target}: provenance for recovered text columns")

    if merged_provenance is not None:
        column_names = list(merged_provenance["columns"])
        print(
            f"recovered-texts: merged {len(column_names)} column(s) x "
            f"{merged_provenance['rowsMergedAny']} Comps row(s) "
            f"({', '.join(column_names)}); rows without recovery: "
            f"{len(merged_provenance.get('rowsWithoutRecovery', []))}, "
            f"rows not trusted: {len(merged_provenance.get('rowsNotTrusted', []))}"
        )
    print(f"wrote {len(tables)} tables, {total_rows} rows to {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
