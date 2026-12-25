---
name: dataobjects-run-tests
description: Use this skill when the user asks to run tests against a specific RDBMS (e.g., mssql2019, pgsql100, mysql57), check available database targets, or prepare the database test environment.
argument-hint: "[rdbms-alias] [optional test filter or project path]"
---

# Goal
Prepare the target RDBMS (or storage, used interchangeably) environment configuration and execute .NET test projects (`dotnet test`) against the specified database alias without corrupting read-only configuration paths.

# Environment Variables & Strict Constraints
You must respect the following rules for the three environment variables:

1. **`DO_CONFIG_FILE` (STRICTLY READ-ONLY)**
   - **Purpose:** Path to a `.txt` file mapping RDBMS aliases to connection strings in `<key>=<value>` format (e.g., `mssql2019=...`, `pgsql100=...`, `mysql57=...`).
   - **Rule:** NEVER modify the `DO_CONFIG_FILE` environment variable, and NEVER write to, edit, or delete the file it points to. Only read it to validate available aliases.

2. **`DO_STORAGE_FILE` (STRICTLY READ-ONLY)**
   - **Purpose:** Path to a `.txt` file whose first line stores the active RDBMS alias for local/human runs (including Visual Studio Test Explorer).
   - **Rule:** NEVER modify the `DO_STORAGE_FILE` environment variable path itself, and NEVER write to, edit, or delete the file it points to. Only read it to know current alias if no alias is provided.

3. **`DO_STORAGE` (PROCESS-SCOPED OVERRIDE)**
   - **Purpose:** Holds the RDBMS alias directly. Takes strict precedence over `DO_STORAGE_FILE`.
   - **Resolution Precedence:**
     1. Check `DO_STORAGE`. If set and non-empty, use its value as the active alias.
     2. Otherwise, read the file at `DO_STORAGE_FILE` and use its trimmed first line if non-empty.
     3. If neither yields an alias, stop and report that no target RDBMS is configured.

# RDBMS alias patterns
Aliases depends on versioning scheme of RDBMS family and follow certain rules
1. **MS SQL Server family** uses prefix 'mssql' uses year as moniker of version. Examples: MS SQL Server 2008 has alias `mssql2008`, MS SQL Server 2008 R2 - `mssql2008r2`, MS SQL Server 2022 - `mssql2022`.
2. **PostgreSQL family** uses prefix 'pgsql' and concat of major and minor versions as moniker of version (8.3 -> 83, 9.0 -> 90, 10 -> 100, 11 -> 110). Examples: PostgreSQL 8.3 has alias `pgsql83`, PostgreSQL 9.2 - `pgsql92`, PostgreSQL 17 - `pgsql170`.
3. **MySQL family** uses prefix 'mysql' and concat of major and minor versions as moniker of version(5.5 -> 55, 5.7 -> 57, 8.0 -> 80), Examples: MySQL 5.6 has alias `mysql56`, MySQL 5.7 - `mysql57`, MySQL 8.0 - `mysql80`.
5. **Firebird family** uses prefix 'firebird' and concat of major and minor versions as moniker of version (2.5 -> 25, 3 -> 30, 4 -> 40), Examples: Firebird 2.5 has alias `firebird25`, Firebird 4 - `firebird40`
6. **SQLite and Oracle Database families** is represented by prefix 'sqlite' and 'oracle' accordingly and major version, like `sqlite3`, `oracle11`.

Alias `default` defines default RDBMS to use for test runs. Use it if no alias provided or when the user has said to test on default RDBMS (storage).
Suffixes 'next' (e.g, `mssqlnext`, `pgsqlnext`) define experimental version, if face such, request explicit permission to use it. 
Suffixes 'cs' (e.g. `mssql2022cs`) means the same as regurlar but value is in form of connection string, **NEVER USE SUCH**. If the user requested such alias, suggest user to use non-'cs' equivalent.

# Execution Workflow

## Step 1: Inspect Environment & Validate Alias
1. Check the current values of `DO_CONFIG_FILE`, `DO_STORAGE_FILE`, and `DO_STORAGE` in the terminal session.
2. Verify `DO_CONFIG_FILE` points to an existing file. Read it to confirm the requested RDBMS alias exists as a `<key>=` entry.
   - If the user did not specify an alias, resolve the currently active alias using the precedence rules above.
   - If the user requested 'default RDBMS' or 'default storage' to be used for tests, use the `default` alias.
   - If the requested alias is missing from `DO_CONFIG_FILE`, list the valid keys found in `DO_CONFIG_FILE` and ask the user which one to use.

## Step 2: Configure Target RDBMS
Choose the configuration mode based on user intent:

- **Default / Automated CLI Run (Scoped to command):**
  - Do **not** alter `DO_STORAGE_FILE` on disk unless asked.
  - Pass `DO_STORAGE=<alias>` scoped strictly to the `dotnet test` process so you don't pollute the user's persistent shell or break parallel Visual Studio Test Explorer expectations.
- **Persistent / Local IDE Prep Mode** (if the user asks to "set", "switch", or "prepare for Visual Studio"):
  - Clear `DO_STORAGE` in the current shell if set (since `DO_STORAGE` overrides `DO_STORAGE_FILE`).
  - Write `<alias>` as the single line in the file pointed to by `DO_STORAGE_FILE`.

## Step 3: Recieve permision to continue or get corrections
1. Show the user following info: the alias (with probable name of RDBMS), the test projects you are going to run.
2. You **MUST** ask to proceed with these settings. If the user rejects - stop, no further run should happen.

## Step 4: Run Tests
1. If only IDE preparation was requested, confirm the active alias and stop.
2. Otherwise, execute `dotnet test` against the target solution, project, or `--filter` requested by the user:
   - **PowerShell:**
     ```powershell
     \$env:DO_STORAGE="<alias>"; try { dotnet test <target-and-args> } finally { Remove-Item Env:DO_STORAGE -ErrorAction SilentlyContinue }
     ```
   - **Bash / sh:**
     ```bash
     DO_STORAGE="<alias>" dotnet test <target-and-args>
     ```

## Step 4: Report Summary
- State the exact **RDBMS alias** used and how it was resolved (`DO_STORAGE` override vs. `DO_STORAGE_FILE`).
- Summarize pass/fail test counts and surface any connection or test failure errors clearly. If more that 7 test fail, ask whether the user wants details on failed tests.
