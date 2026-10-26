// Refuses edits to tests locked by build/test-lock.sh (the red phase of the
// start-story skill). Mirrors build/agent-hooks/test-lock-guard.py for Claude Code.
// opencode v2 reads the default export's `id` and `setup`; `server()` is the v1 hook.
import { existsSync, readFileSync } from "fs";
import { isAbsolute, join, relative } from "path";

const EDIT_TOOLS = new Set(["edit", "write", "patch", "apply_patch", "multiedit"]);

const lockedPaths = (directory) => {
  const lockFile = join(directory, ".test-lock");
  if (!existsSync(lockFile)) return new Set();
  return new Set(
    readFileSync(lockFile, "utf8").split("\n").slice(1).map((l) => l.trim()).filter(Boolean),
  );
};

const targets = (directory, args) => {
  const paths = [args?.path, args?.filePath, args?.file_path].filter(Boolean);
  const patch = args?.patchText ?? args?.patch ?? "";
  for (const m of String(patch).matchAll(/^\*\*\* (?:Update|Add|Delete) File: (.+)$/gm)) paths.push(m[1].trim());
  return paths.map((p) => (isAbsolute(p) ? relative(directory, p) : p));
};

const guard = (directory, tool, args) => {
  if (!EDIT_TOOLS.has(tool)) return;
  const locked = lockedPaths(directory);
  if (locked.size === 0) return;
  const hit = targets(directory, args).find((p) => locked.has(p));
  if (hit) {
    throw new Error(
      `${hit} is a locked red-phase test (build/test-lock.sh status). Do not weaken or edit it. ` +
        "If it is wrong, stop and tell the owner; only they approve build/test-lock.sh unlock.",
    );
  }
};

export default {
  id: "soarscore.test-lock",

  async setup(ctx) {
    const directory = ctx.location?.directory ?? process.cwd();
    await ctx.tool.hook("execute.before", (event) => guard(directory, event.tool, event.input));
  },

  async server({ directory }) {
    return {
      "tool.execute.before": async (input, output) => guard(directory, input.tool, output.args),
    };
  },
};
