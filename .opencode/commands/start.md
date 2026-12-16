---
description: Load project context and report what changed since docs were last updated
agent: plan
---
Read `AGENTS.md` and `docs/STATE.md`.
Run `git log -1 --format=%h -- docs/STATE.md` to get the docs hash.
Then run `git log --oneline <hash>..HEAD`, `git status --short`, and `git branch --show-current`.
Report in at most 10 lines: branch, uncommitted files, commits since docs hash, top three Next items, and whether `/sync-docs` is advisable.
Make no changes.
Stop and wait for my instruction.
