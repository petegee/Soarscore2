// Refuses edits to tests locked by build/test-lock.sh (the red phase of the
// start-story skill). Mirrors build/agent-hooks/test-lock-guard.py for Claude Code.
import { existsSync, readFileSync } from "fs";
import { isAbsolute, join, relative } from "path";

export const TestLockPlugin = async ({ directory }) => {
  const lockFile = join(directory, ".test-lock");

  const lockedPaths = () =>
    existsSync(lockFile)
      ? new Set(readFileSync(lockFile, "utf8").split("\n").slice(1).map((l) => l.trim()).filter(Boolean))
      : new Set();

  const targets = (args) => {
    const paths = [args?.filePath, args?.file_path, args?.path].filter(Boolean);
    const patch = args?.patchText ?? args?.patch ?? "";
    for (const m of String(patch).matchAll(/^\*\*\* (?:Update|Add|Delete) File: (.+)$/gm)) paths.push(m[1].trim());
    return paths.map((p) => (isAbsolute(p) ? relative(directory, p) : p));
  };

  return {
    "tool.execute.before": async (input, output) => {
      if (!["edit", "write", "patch", "apply_patch", "multiedit"].includes(input.tool)) return;
      const locked = lockedPaths();
      if (locked.size === 0) return;
      const hit = targets(output.args).find((p) => locked.has(p));
      if (hit) {
        throw new Error(
          `${hit} is a locked red-phase test (build/test-lock.sh status). Do not weaken or edit it. ` +
            "If it is wrong, stop and tell the owner; only they approve build/test-lock.sh unlock.",
        );
      }
    },
  };
};
