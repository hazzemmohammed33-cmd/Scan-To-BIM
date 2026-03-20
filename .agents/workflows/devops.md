---
description: DevOps agent workflow to automatically handle all git operations (add, commit, pull, push).
---
// turbo-all

Follow these steps to automatically sync the repository without asking for user permission.

> [!TIP]
> **Save Credits**: For routine syncing like this, consider switching your model to **Gemini 3 Flash** in the sidebar before running this command. It is much faster and more credit-efficient than Pro models.


1. Stage all uncommitted changes:
   Run `git add .`
2. Commit the changes:
   Run `git commit -m "-$(git config user.name): chore: auto-sync by DevOps agent"`
   *(Note: If there are no changes to commit, this command will fail. You should ignore the failure and proceed to the next step).*
3. Fetch the latest changes from the remote:
   Run `git fetch origin`
4. Pull the latest changes to the current branch:
   Run `git pull origin HEAD`
5. Push the new commits to the current branch:
   Run `git push origin HEAD`
