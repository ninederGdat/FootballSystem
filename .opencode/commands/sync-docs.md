---
description: Bring docs up to date with commits made without a doc update
agent: build
---
Get the base with `git log -1 --format=%h -- docs/STATE.md`.
Run `git diff --stat <base>..HEAD`.
Open only changed files related to routes, DTOs, models, mappers, sync behavior, or schema.
Update matching doc sections according to the Docs routing table in `AGENTS.md`.
Add one line to "Recent" in `docs/STATE.md`.
Never commit.
