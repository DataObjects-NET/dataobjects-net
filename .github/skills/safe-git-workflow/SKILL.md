---
name: safe-git-workflow
description: Safe local Git operations (status, diff, add, commit, branch) without pushing to remote repositories. Use whenever performing version control tasks.
---

# Safe Git Operations

## Strict Prohibitions
- **NEVER** execute `git push` (with or without flags such as `--force`, `-u`, or `--tags`).
- **NEVER** execute destructive history-rewriting or state-wiping commands (`git reset --hard`, `git clean -fd`, `git push --force`, `git branch -D`).
- If a user asks to push changes or if a workflow reaches the point of pushing, **stop immediately**, summarize the local commits ready to be pushed, and ask the user to push manually or give explicit confirmation.

## Allowed Workflow
1. **Inspect First.** Run `git status` and `git diff` to verify modified files before staging.
2. **Check Secrets.** Ensure no `.env` files, API keys, or credentials are staged.
3. **Stage & Commit.** Use `git add <files>` and `git commit -m "<type>: <description>"` for local commits only.
4. **Handoff.** Report the commit hash and branch name to the user once committed locally.
