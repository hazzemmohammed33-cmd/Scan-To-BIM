# Directive: Repository Sync (DevOps)

## Goal
Automatically synchronize all local changes with the remote repository (staging, committing, pulling, and pushing).

## Inputs
- None (operates on the current working directory)

## Process (Layer 2 Orchestration)
1. Read this directive.
2. Ensure the environment is a valid Git repository.
3. Call `execution/sync_repo.py` to perform the deterministic sync operations.

## Execution Tool
- [sync_repo.py](file:///d:/ITI/PCO%20project/PointCloudPipeline/execution/sync_repo.py)

## Expected Output
- Local changes committed with a personal prefix (`-Name: chore: ...`).
- Local branch synchronized with `origin/HEAD`.

## Edge Cases
- **No changes to commit**: The script will handle this gracefully.
- **Merge conflicts**: If `git pull` fails due to conflicts, the agent (Layer 2) must pause and ask for user intervention or resolve manually if possible.
