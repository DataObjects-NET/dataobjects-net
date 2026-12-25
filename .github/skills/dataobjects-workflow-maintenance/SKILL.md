---
name: dataobjects-workflow-maintenance
description: Maintain, create, review, or categorize GitHub Actions workflows in .github/workflows/ (auto-<alias>-tests.yml, dispatched-*-tests.yml, reusable-*.yml, and supporting workflows). Covers trigger tiers, path filters, .NET matrices, driver inheritance, dispatch inputs, and naming marks.
argument-hint: "[optional: workflow file name or DB alias]"
---

# Objective
Maintain `.github/workflows/` according to repository conventions (tiered trigger scopes, manual dispatch workflows, reusable contracts, naming marks) without breaking security gating, concurrency, or formatting.

## Strict Guardrails
- **User Intent Overrides:** If user instructions conflict with this skill, follow the user. Ask before assuming rules are outdated.
- **Never Guess Ambiguities:** Ask the user before changing workflow tiers, adding/removing naming marks (🔅), or creating/deleting workflows for driver versions lacking Docker containers.
- **No Hardcoded Assignments:** Bucket assignments change over time. Always read the target file's header comment (line 1 under `run-name:`, e.g., `# Hot run ...`) as the single source of truth.
- **Reference Implementation:** Use the **pgsql** family (`auto-pgsql*-tests.yml`) as the canonical template for structure, comments, and filter formatting across all four tiers.

## 1. Auto-Test Tier Model (`auto-<alias>-tests.yml`)
Assign tiers based on **DB version importance and support status**, not filter size.

- **HOT** *(Flagship version(s) of active families; max 1–2 per family)*
  - **Scope:** Broadest — main library (minus project files), Framework, full test projects, weaver, `Extensions/**`.
  - **`#provider`:** Entire provider code (all present/future versions) minus project files and NuGet content.
  - **Matrix:** All LTS TFMs (including EOL-but-LTS like `net6.0`).

- **WARM** *(Less attended families or versions; effectively HOT for families with no HOT entries)*
  - **Scope:** Full main surface — core (`Attributes`, `Building`, `Linq`, `Metadata`, `Providers`, `Rse`, `Upgrade`, `Reflection`, `Sql`) + `Extensions/**` + own container files + targeted tests.
  - **`#provider`:** Own version folder **+ all older version folders** (cumulative).
  - **Matrix:** Single TFM.

- **COLD** *(Overlapping features or EOL versions still used by customers)*
  - **Scope:** Storage layer only — core (`Providers`, `Rse`, `Upgrade`, `Sql`) + own container + targeted tests.
  - **`#provider`:** Own version folder **+ all older version folders** (cumulative).
  - **Matrix:** Single TFM.

- **FREEZING-COLD** *(Very old EOL, unpopular, short-lived, or superseded by cumulative DB releases, similar to how .NET 10 (LTS) suppresses .NET 9 (short-lived))*
  - **Scope:** Minimal — own container files + provider/driver changes + the on-demand trigger file only. (No core paths, no test paths, no `Extensions/**`)
  - **`#provider`:** Own version folder **+ all older version folders** (cumulative).
  - **Matrix:** Single TFM.

## 2. Auto-Test Anatomy & Conventions
1. **Header & Naming Marks:**
   - `name:` emoji order: `⚙` + `[DB Family Emoji]` + `[Optional: 🔅 flagship sun mark]`.
   - First line under `run-name:` MUST be the tier comment (`# Hot run ...`, `# Warm Run ...`, `# Cold Run ...`, `# Freezing-cold Run ...`).
2. **Triggers (`on:`):**
   - Must define `push`, `pull_request`, and `pull_request_review` against the supported branches found in sibling workflows.
   - All three triggers MUST contain **identical `paths:` blocks**.
3. **Path Filter Formatting:**
   - Preserve exact comment separators (`# containers`, `# extensions code only`, `# main project ...`, `# provider`, `# main test project ...`, `# sql tests ...`, `# ability to trigger on demand`).
   - Exclude other vendors via `!<Tests.Sql path>/<OtherVendor>/**`; leave the workflow's own vendor commented out (`# !<path>`).
4. **Concurrency & Permissions:**
   - Keep `concurrency:` grouped by `${{ github.workflow }}-${{ github.ref }}` with `cancel-in-progress: true`.
   - Keep `permissions:` read-only (`contents: read`, `actions: read`, `checks: read`).
5. **Security Gating (`if:`):**
   - Copy verbatim from sibling workflows (allows team pushes, internal PRs, or approved external PRs). **Never weaken.**
6. **Job Execution:**
   - Calls `.github/workflows/<reusable-workflow>.yml@<branch-ref>`. Copy `uses:` ref and `with:` inputs from a sibling workflow.

## 3. Dispatched Test Workflows (`dispatched-*-tests.yml`)
Manual on-demand workflows grouping multiple versions of the same DB family/generation.

- **Naming & Grouping:**
  - Filename pattern: `dispatched-<family-or-gen>-tests.yml`.
  - `<family-or-gen>` is either a full RDBMS family (e.g. `firebird`, `mssql`, `sqlite`) or a generation split (e.g. `mysql5` for v5.5–v5.7, `mysql8` for v8.0–v8.4, `pgsql9` for v9.0–v9.6, `pgsql10` for v10.x–v19.x).
  - `name:` starts with `🛠` followed by the DB family emoji (e.g., `🛠📚 MS SQL Server tests`). Never use `🔅` on dispatched workflows.
- **Inputs (`on.workflow_dispatch.inputs`):**
  - Global inputs: `specific_sha` (`string`, optional, default `''`), `show_all_fails` (`boolean`, required, default `false`), `publish_raw_results` (`boolean`, required, default `false`).
  - Version toggles: One `boolean` input per DB version (`required: true`), defaulting `true` for frequently used versions and `false` for rarely used ones. It is up to the user to decide which is which.
- **Permissions & Concurrency:**
  - `concurrency:` uses `${{ github.workflow }}-${{ github.ref }}` with `cancel-in-progress: true`.
  - `permissions:` requires `contents: read`, `actions: read`, `checks: write`.
- **Job Structure:**
  - One job per DB version (`test_on_<alias>`), gated by `if: ${{ inputs.<alias> }}`.
  - Defines `strategy.matrix.net` (copy TFM list from sibling dispatched workflows) and calls `reusable-storage-dependant-tests.yml@<branch-ref>`.
  - Passes boolean dispatch inputs via `${{ fromJSON(inputs.<name>) }}` and forwards `specific_sha: ${{ inputs.specific_sha }}`.

## 4. Provider Driver Inheritance
- Drivers live in `Orm/Xtensive.Orm.<Rdbms>/` (typically `Sql.Drivers.<Rdbms>` or subfolders under `Sql`). Always inspect the directory; layouts vary.
- Newer drivers inherit from older versions. Changes to older drivers can break newer servers—**always include older driver folders cumulatively**, even if an older version has no Docker container.
- Non-existent future driver paths in `paths:` are intentional and harmless; keep them for forward compatibility.
- Certain driver versions may not have a workflow, especially old ones - it is intentional and normal situation for various reasons (e.g. lack of Docker container or some other reason). But if it becomes suspicious, mention it and ask user for clarification, rather than apply changes on your own  

## 5. Reusable & Supporting Workflows
- **Reusable (`reusable-*.yml`):** Consumes `publish_raw_results`, `show_all_fails`, `specific_sha`, and execution flags (`run_main`, `run_sql`, `run_extensions`, etc.). Update all callers if modifying reusable inputs.
- **Supporting:**
  - `delete-workflow-runs.yml`: Runs on `master` only; cleans closed PRs, inactive workflows, and expired runs bucketed by event type (`push`, `pull_request`, `schedule`, `workflow_dispatch`). Add a bucket if introducing a new event type.
  - `autobuild-on-push-and-pr.yml` & `build_on_tag_push.yml`: Release/build pipelines; do not modify unless explicitly requested.

## 6. Execution Checklist
1. **Read First:** Read target and sibling workflows completely before editing.
2. **Surgical Edits:** Preserve indentation, blank-line separators, comments, and OS-specific line endings (CRLF on Windows, LF for the rest, git converts them to LF internally anyway). Do not alter unrelated filters.
3. **Validate:** Run `py -3 -c "import yaml, sys; yaml.safe_load(open(sys.argv[1], encoding='utf-8'))" <file>` and inspect `git diff`.
4. **Git Rules:** Prefix commit messages with `Github WFs:`. **Never use emoji in commit messages** (describe marks in words). Follow `safe-git-workflow`.
