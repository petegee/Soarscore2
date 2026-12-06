# Seed classes — the authoring source

The twenty-three Competition Class definitions, authored as C# records per ADR-0002 §2,
plus the five-tape catalogue. The C# is the sole source of truth; the canonical
JSON under `json/` is checked in, byte-exact, and CI-enforced — the seed-corpus
drift guard fails the build when regenerating differs from what is committed.

**This project never ships.** The review surface is the C# itself — rule citations
carried across as comments — answering *Does this match the rulebook?*

Rule references stop at the repository boundary (ADR-0002 §7). They are an
authoring-side property and do not enter the model, the wire format, the stored
definition or `AdoptedRules`.

## Running it

```
dotnet run --project tools/Soarscore.SeedData
```

Regenerates the committed corpus (`json/*.json` and `json/tapes/*.json`) and checks
four things: the round trip
JSON → records → JSON is byte-identical, the source-generated context agrees with
reflection in both directions, the deepest path stays inside the ingestion depth
limit, and each definition's content hash is printed (ADR-0002 §5 — not a
version; it is what makes a replay provable and drift detectable).

The emitter owns those directories and keeps them reproducible: before emitting
it deletes the `*.json` files it owns — top level of `json/` only, and the same
in `json/tapes/` before the tape loop — so a definition removed from the C#
leaves no orphan JSON behind to ship, and every file is written with fixed `\n`
line endings so regenerating on any OS produces byte-identical files.

Byte comparison, not record comparison: `ImmutableArray<T>.Equals` is
reference-based, so `definition.Equals(reread)` is false for every definition in
the corpus even when the JSON matches exactly.

## Checking for drift

```
dotnet run --project tools/Soarscore.SeedData && git status --porcelain tools/Soarscore.SeedData/json
```

Empty output means no drift: the regenerated corpus is byte-identical to what is
committed, including the file set. Any line of output — added, modified, or
deleted — is drift; re-run the tool and commit `tools/Soarscore.SeedData/json/`
in the same commit as the C# change. CI runs this same recipe as the seed-corpus
drift guard.

## Writing a class

The model only ever holds expanded instances, so sharing is plain C#:

| To | Write |
|---|---|
| vary one task from another | `TaskY with { … }` |
| share metrics across tasks | a shared `ImmutableArray<MetricDefinition>` property |
| share a scoring table | a shared `ImmutableArray<LookupRow>` / `<Band>` property |
| let the CD set a value | `NumberOrParam.Param(…)` / `FlagOrParam.Param(…)` |
| add terms before / after normalisation | `TaskDefinition.Score` / `.ScoreNormalised` |

A value object restated inside a `with` takes the *default* for any member left
unset, not the parent's value.

## Status of the transcription

ADR-0002 §6 requires each class to be reviewed **against the rule refs**, class by
class — re-deriving from the source is what catches a transcription error. That review has **not** happened.
Until it has, treat the twenty-three definitions as untranscribed-but-plausible, and
check F3K Tasks E and H against the worked examples in the rule text
(`F3K.11.5` → 142 s, `F3K.11.8` → 569 s) rather than against each other — the
failure there is silent in both directions.
