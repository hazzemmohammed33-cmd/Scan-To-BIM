---
trigger: always_on
---

After completing any task or substantial prompt interaction, you MUST log the activity to the `team-activity.md` file in the repository root.

Log format (Append to a table):
| Timestamp | User | Model | Task Category | Summary | Tool Calls |
| :--- | :--- | :--- | :--- | :--- | :--- |

Details to include:
- **Timestamp**: Local time.
- **User**: Use $(git config user.name).
- **Model**: Identify the model being used if possible, or use "Current Session Model".
- **Task Category**: (e.g., DevOps, C# Coding, Research, Debugging).
- **Summary**: 1-sentence description of what was done.
- **Tool Calls**: Total number of tool calls made in this turn.

Goal: Provide the team with a global audit trail to monitor credit usage and activity.
