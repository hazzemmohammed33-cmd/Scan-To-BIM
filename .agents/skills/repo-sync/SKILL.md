---
name: repo-sync
description: Use this skill whenever the user wants to synchronize their local repository changes with the remote GitHub repository. This includes staging, committing, pulling, and pushing changes. Trigger this skill when the user says "sync", "push my changes", "update the repo", or "run the sync process".
---

# Repository Sync Skill

This skill allows the assistant to efficiently manage repository synchronization.

## When to Use
- When the user wants to push local work to GitHub.
- When the user wants to pull the latest changes from the team.
- When you need to ensure the local environment is up-to-date before starting a new task.

## How to Execute Sync
1.  Check for uncommitted changes using `git status`.
2.  If changes exist, stage them with `git add .`.
3.  Commit changes with a clear message: `-$(git config user.name): chore: sync repository`.
4.  Fetch and pull updates from the remote to handle any incoming changes.
5.  Push your commits to origin.

> [!IMPORTANT]
> Always verify that the current branch is correct before pushing.

## Credit Efficiency Tip
If performing many small syncs throughout the day, recommend the user use the `/sync` workflow or a cheaper model like **Gemini 1.5 Flash**.
