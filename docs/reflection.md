# Milestone 2 — Reflection on the AI-native SDLC flow

Team: Semen, Elnara, Fanuel · Branch: Milestone2

## What we built

The AI layer in source control: `copilot-instructions.md`, five skills (prime, plan-feature, execute, validate, commit), the R-PIV agents plus optional api-layer and data-layer agents, and the GitHub MCP config.

## Reflection

The AI-native flow helped us work faster. Instead of jumping straight into code, we went through Research → Plan → Implement → Validate. The AI read the relevant code, wrote a plan we could review, implemented it task by task, and added unit tests. Because the plan listed every step up front, it also caught things we might have missed. Examples are regenerating `docs/swagger.json`, checking how sold listings behave, and noticing that `.gitignore` would have hidden `.vscode/mcp.json`.

However, the AI wasn't always right. Some of its tests expected behavior that wasn't actually a bug, so we had to decide whether the code or the test was wrong. We also changed how it tested: we had it write proper xUnit tests in the test project instead of relying on a throwaway scratchpad script. Restructuring the AI layer caused a problem too. Moving `.claude/` to `.github/` instead of copying it broke the paths in `CLAUDE.md` and the solution file, and we had to update them to point at `.github/`.

Human judgment was still needed throughout. We decided which findings were real, which were acceptable to defer, and which changes to keep. We also checked that the work stayed within the architecture rules, such as calling other areas only through service interfaces. Overall, the AI was a real help, but only because we reviewed and verified its work rather than accepting it as-is.
