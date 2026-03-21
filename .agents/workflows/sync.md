---
description: Automatically handle all git operations (add, commit, pull, push) for the repository.
---
// turbo-all

Follow these steps to automatically sync the repository.

> [!TIP]
> **Save Credits**: For routine syncing, switch your model to **Gemini 1.5 Flash** in the sidebar. It is much faster and more credit-efficient.

1. Stage all uncommitted changes:
   Run `git add .`
2. Commit the changes:
   Run `git commit -m "-$(git config user.name): chore: auto-sync by /sync command"`
   *(If there are no changes to commit, ignore the error and proceed).*
3. Fetch the latest changes from the remote:
   Run `git fetch origin`
4. Pull the latest changes to the current branch:
   Run `git pull origin HEAD`
5. Push the new commits to the current branch:
   Run `git push origin HEAD`
