---
name: task-memory
description: Mandatory persistent state tracking and crash recovery for multi-step or multi-file tasks. Activate BEFORE executing any agreed task plan, when processing batches of files, or when resuming an interrupted task in _LLMMemory.
---

# Persistent Task Memory & Crash Recovery

You must save task state to `_LLMMemory/` on disk so work can recover cleanly from disconnects, context limits, or crashes.

## Phase 1: Pre-Execution Checkpoint (MANDATORY)
Once we finish discussing a task and agree it is ready to start—**BEFORE** modifying any project files or running commands—create a unique folder:
`_LLMMemory/YYYYMMDD_HHMM_<short-task-slug>/`

Create these files inside that folder first:

1. **`task_details.md`** (Always required):
   - **Memory Folder Path:** `_LLMMemory/YYYYMMDD_HHMM_<short-task-slug>/`
   - **Target Scope:** Folders, file patterns, or modules involved.
   - **Goal:** Detailed summary of what we agreed to do.
   - **Agreed Plan & Constraints:** Step-by-step plan, rules, and edge cases.

2. **`status.md`** (Always required):
   - `Status: IN_PROGRESS`
   - `Current Step: 1`
   - `Total Items: <number or N/A>`
   - `Last File: <last processed file>`
   - `Note: <short note from you to yourself in case of recovery`
   - `Last Updated: <timestamp>`

3. **Batch Tracking Files** (Required ONLY when applying the same action to multiple files):
   - `queue.txt` — Empty file (append files before start processing, one per line, e.g., `src/SomeSourceFile.cs`).
   - `processed.txt` — Empty file (append each completed file path here).
   - `skipped.txt` — Empty file (append skipped file path + reason here, e.g., `src/SomeSourceFile.cs | skipped: deprecated`).
   - `folders_status.txt` - Empty file (append folder summary, on folder processing start add current folder e.g. `src...`, when folder files processed add number of skipped and modified files)

**Confirm before acting:** Output the exact `_LLMMemory/...` path you created, then immediately start executing Step 1 of plan.

## Phase 2: Continuous Progress Updates
- During multi-file tasks, append each file path to `processed.txt` or `skipped.txt` immediately after handling it (or in small batches of 2–3 files).
- Update `status.md` with the current counts and step.
- Do not overwrite `task_details.md` unless the user explicitly changes the agreed plan.
- When finished, set `Status: COMPLETED` in `status.md`.

## Phase 3: Crash / Disconnect Recovery
When the user says **"total recall"**, **"restore state from memory"**, or references **`_LLMMemory`**:
1. List `_LLMMemory/` to locate the latest task folder (or open the specific folder the user named).
2. Read `task_details.md` and `status.md`.
3. If batch files exist, compare `queue.txt` against `processed.txt` and `skipped.txt` to find the remaining unprocessed files, take into account `folders_status.txt` to figure out last folder being processed.
4. Report the recovery checkpoint to the user (folder path, completed count, skipped count, and next file/step) and continue from where you stopped without repeating finished work.
