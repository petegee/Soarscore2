// graphify OpenCode plugin
// Injects a knowledge graph reminder before the first shell tool call when the graph exists.
//
// Ported by hand to the opencode v2 plugin shape (a default export with `id` and
// `setup`); `server()` keeps the v1 hook for older opencode. `graphify install`
// may overwrite this file with its v1-only template — if the reminder disappears
// in opencode v2, restore this version.
//
// IMPORTANT: keep the reminder string free of backticks and $(...) constructs.
// The hook prepends `echo "<reminder>" ; <cmd>` to the agent's shell command;
// backticks inside the double-quoted echo trigger bash command substitution,
// which both corrupts tool output and silently executes the very graphify
// command we are only suggesting. Plain words render fine in opencode's TUI.
import { existsSync } from "fs";
import { join } from "path";

// ';' not '&&' — Windows PowerShell 5.1 rejects '&&' as a statement
// separator, breaking the first bash command of the session (#1646).
const REMINDER =
  'echo "[graphify] knowledge graph at graphify-out/. For focused questions, run graphify query with your question (scoped subgraph, usually much smaller than GRAPH_REPORT.md) instead of grepping raw files. Read GRAPH_REPORT.md only for broad architecture context." ; ';

const SHELL_TOOLS = new Set(["shell", "bash"]);

export default {
  id: "graphify.reminder",

  async setup(ctx) {
    const directory = ctx.location?.directory ?? process.cwd();
    let reminded = false;

    await ctx.tool.hook("execute.before", (event) => {
      if (reminded || !SHELL_TOOLS.has(event.tool)) return;
      if (!existsSync(join(directory, "graphify-out", "graph.json"))) return;
      if (typeof event.input?.command !== "string") return;
      event.input.command = REMINDER + event.input.command;
      reminded = true;
    });
  },

  async server({ directory }) {
    let reminded = false;
    return {
      "tool.execute.before": async (input, output) => {
        if (reminded || !SHELL_TOOLS.has(input.tool)) return;
        if (!existsSync(join(directory, "graphify-out", "graph.json"))) return;
        output.args.command = REMINDER + output.args.command;
        reminded = true;
      },
    };
  },
};
