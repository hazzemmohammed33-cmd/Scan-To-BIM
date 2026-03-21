## MCP Setup for the Team

To use the GitHub MCP tools, each team member needs to update their `mcp_config.json` (located at `C:\Users\YourName\.gemini\antigravity\mcp_config.json` on Windows).

Copy and paste the following configuration:

```json
{
  "mcpServers": {
    "github-mcp": {
      "command": "npx",
      "args": [
        "-y",
        "@modelcontextprotocol/server-github"
      ],
      "env": {
        "GITHUB_PERSONAL_ACCESS_TOKEN": "PASTE_YOUR_GITHUB_TOKEN_HERE"
      }
    }
  }
}
```

> [!IMPORTANT]
> You must generate a **Personal Access Token (classic)** or a **Fine-grained token** with `repo` permissions to use these tools.
