---
name: safe-git-workflow
description: Safe local Git operations (status, diff, add, commit, branch) without pushing to remote repositories. Use whenever performing version control tasks.
---

# Safe Git Operations

## Strict Prohibitions
- **NEVER** execute `git push` (with or without flags such as `--force`, `-u`, or `--tags`).
- **NEVER** execute destructive history-rewriting or state-wiping commands (`git reset --hard`, `git clean -fd`, `git push --force`, `git branch -D`).
- **NEVER** add `Co-authored-by:` trailers (or any AI attribution) to commit messages, even when tooling defaults suggest it.
- If a user asks to push changes or if a workflow reaches the point of pushing, **stop immediately**, summarize the local commits ready to be pushed, and ask the user to push manually or give explicit confirmation.

## Allowed Workflow
1. **Inspect First.** Run `git status` and `git diff` to verify modified files before staging.
2. **Check Secrets.** Ensure no `.env` files, API keys, or credentials are staged.
3. **Stage & Commit.** Use `git add <files>` and `git commit -m "<type>: <description>"` for local commits only. Commit message conventions:
   - Strongly AVOID using emoji in commit messages, in edge situations when you have to - describe marks/symbols in words instead.
   - Prefer a short single-line message; for multi-part changes, use a title line followed by a short human-friendly bullet-point body (without getting too specific).
4. **Handoff.** Report the commit hash and branch name to the user once committed locally.
