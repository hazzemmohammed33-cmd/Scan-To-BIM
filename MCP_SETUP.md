# MCP Setup Guide for Teammates

This repository uses **Model Context Protocol (MCP)** to allow AI agents (like Claude or Gemini) to interact with external tools (GitHub, Revit, and Stitch). Follow these steps to set up your environment.

## 1. Locate your MCP Configuration File

Depending on your OS, your local configuration file is usually found here:

- **Windows**: `%USERPROFILE%\.gemini\antigravity\mcp_config.json`
- **macOS**: `~/Library/Application Support/Gemini/antigravity/mcp_config.json`

If the directory or file doesn't exist, you may need to create it.

## 2. Copy the Template

1. Open `mcp_config.example.json` from the root of this repository.
2. Copy its contents into your local `mcp_config.json`.
3. **If you already have other servers configured**, merge the `mcpServers` object instead of overwriting the whole file.

## 3. Configuration Details

### A. GitHub MCP
Replace `<YOUR_GITHUB_TOKEN_HERE>` with a **GitHub Personal Access Token (classic)**.
- **Permissions needed**: `repo`, `read:org`, `user`.
- **Generate one here**: [https://github.com/settings/tokens](https://github.com/settings/tokens)

### B. Revit MCP
1. Clone the `mcp-servers-for-revit` repository to your machine.
2. Run `npm install` and `npm run build` in that repository to generate the `build/index.js` file.
3. Update the `args` path in your `mcp_config.json` to point to the absolute path of `index.js` on your machine.

### C. Stitch MCP
Stitch uses an API key for the default proxy setup in `mcp_config.example.json`.

1. Create a Stitch API key from [https://stitch.withgoogle.com/settings](https://stitch.withgoogle.com/settings).
2. In your local `mcp_config.json`, find the `stitch` server entry.
3. Replace `<YOUR_STITCH_API_KEY_HERE>` inside the `env` block:

```json
"stitch": {
  "command": "npx",
  "args": [
    "@_davideast/stitch-mcp",
    "proxy"
  ],
  "env": {
    "STITCH_API_KEY": "<YOUR_STITCH_API_KEY_HERE>"
  }
}
```

The key belongs in `env.STITCH_API_KEY`. Do not put the real key in `mcp_config.example.json`; use only your local `mcp_config.json`.

Alternative direct HTTP setup for Antigravity uses `serverUrl` and an `X-Goog-Api-Key` header:

```json
"stitch": {
  "serverUrl": "https://stitch.googleapis.com/mcp",
  "headers": {
    "X-Goog-Api-Key": "<YOUR_STITCH_API_KEY_HERE>"
  }
}
```

## 4. Verification

Restart your AI assistant/client. You can verify the connection by asking your agent:
> "Can you see the Revit, GitHub, and Stitch MCP servers in your configuration?"

For Stitch-specific diagnostics, run:

```powershell
npx @_davideast/stitch-mcp doctor --verbose
```

---

> [!CAUTION]
> **NEVER** commit your local `mcp_config.json` to GitHub. It contains private access tokens. Use the `.example` file for sharing configuration changes.

## 5. Secrets and Local Config Checklist

Before committing:
- Keep secrets in local-only files such as `.env`, `credentials.json`, `token.json`, and local `mcp_config.json`.
- Share only template/config examples in git (for example `mcp_config.example.json`).
- Never paste tokens into tracked markdown/code files.
- If a secret is committed by mistake, rotate it immediately and remove exposure in follow-up commits.
