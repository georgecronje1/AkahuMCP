# AkahuMCP

AkahuMCP is a .NET 10 stdio MCP server for a personal Akahu app. It mirrors settled transactions into a local SQLite database and exposes deterministic MCP tools for importing, syncing, listing, and analysing spending.

## Quick start

Install the .NET 10 SDK and run the server from the repository root.

```sh
dotnet run --project src/AkahuMcp.Server
```

To try it offline, call `import_transactions_from_file` from your MCP client against a fresh
database and use the default file. The import replaces existing transactions by default. The included sample is generated from a fictional household and can be rebuilt
with `dotnet run tools/GenerateSampleTransactions.cs`. The sample import works without Akahu
credentials.

## Current capabilities

- Import the synthetic `sample-transactions.json` fixture into SQLite for offline use.
- Sync settled transactions from Akahu's `/v1/transactions` endpoint.
- Verify MCP liveness with `ping` and verify Akahu connectivity and credentials with `health_check`.
- Query local data through MCP tools for transaction lists, spend summaries, merchant comparisons, top merchants, and category breakdowns.
- Compare merchant spend month-over-month using `yyyy-MM` month buckets aligned to `Pacific/Auckland` by default.

## Local configuration

To sync live transactions, use the App ID Token and User Access Token from your Akahu Personal App. Store the tokens using .NET User Secrets for the server project.

Set the Akahu credentials with these commands:

```powershell
dotnet user-secrets set "Akahu:AppToken" "<your X-Akahu-Id value>" --project src/AkahuMcp.Server
dotnet user-secrets set "Akahu:UserAccessToken" "<your user access token without the 'Bearer ' prefix>" --project src/AkahuMcp.Server
```

Live sync requires both values.

- `Akahu:AppToken` is the value sent in the `X-Akahu-Id` header.
- `Akahu:UserAccessToken` is the bearer token value sent in the `Authorization` header.

The Akahu base URL is configured in `src/AkahuMcp.Server/appsettings.json` and defaults to `https://api.akahu.io`.

## Local data

The server creates `data/akahu.db` under its working directory. To use a different
database, set `Storage__DatabasePath` before starting the server. Keep personal JSON
exports under the Git-ignored `local/` directory. Keep tokens in your local secret
store.

Your MCP client receives the results of every tool call it makes. Check where the
client processes and stores messages before connecting live bank data.

## Add to mcp.json

If you want VS Code Copilot Chat to launch this server as an MCP server, add it to either:

- `.vscode/mcp.json` in this workspace, or
- your user-profile `mcp.json` via `MCP: Open User Configuration`

Workspace configuration example:

```json
{
	"servers": {
		"akahu-mcp": {
			"type": "stdio",
			"command": "dotnet",
			"args": [
				"run",
				"--project",
				"src/AkahuMcp.Server"
			],
			"cwd": "${workspaceFolder}"
		}
	}
}
```

Notes:

- Use workspace configuration if you want the server to run against this repo and pick up the project user-secrets you configured for `src/AkahuMcp.Server`.
- For a global `mcp.json`, use the absolute path to your checkout as `cwd`.
- You should not need to put Akahu secrets into `mcp.json` if the project user-secrets are set.
- After saving `mcp.json`, let VS Code trust and start the server, then the tools should appear in chat.

## Useful MCP tools

- `ping`
- `health_check`
- `import_transactions_from_file`
- `sync_transactions`
- `get_sync_status`
- `list_transactions`
- `summarize_spend`
- `compare_spend_by_merchant`
- `compare_spend_by_merchant_by_month`
- `top_merchants`
- `spending_by_category`

Example prompt your MCP client should be able to route into the curated tools:

```text
How much did the sample household pay to Afterpay in May 2025 versus April 2025?
```

## Tests

```powershell
dotnet test AkahuMCP.sln
```
