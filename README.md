# AkahuMCP

AkahuMCP is a local MCP server for exploring Akahu transactions. It stores settled transactions in SQLite and provides tools to search transactions, summarise spending, and compare merchants or categories.

## Getting started

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then clone and build the project.

   ```sh
   git clone https://github.com/georgecronje1/AkahuMCP.git
   cd AkahuMCP
   dotnet build src/AkahuMcp.Server
   ```

2. In your MCP client, add a **stdio** server with the checkout as its working directory. Use `dotnet` as the command and these arguments.

   ```text
   run --no-build --project src/AkahuMcp.Server
   ```

   VS Code can reuse the included [workspace configuration](.vscode/mcp.json). Open the checkout as a folder and look for `akahu-mcp` under MCP Servers. See the [VS Code setup guide](https://code.visualstudio.com/docs/agents/reference/mcp-configuration#editor-forwarding-to-copilot) for configuration support.

3. With a fresh local database, ask your client to **run `ping`, then call `import_transactions_from_file` with no arguments**. `ping` returns `pong`, and the import loads 613 fictional transactions. This works without Akahu credentials. The import replaces existing transactions by default.

### Try the sample

Ask “How much did the sample household spend at Afterpay in May 2025 compared with April 2025?”

| Month | Afterpay spend |
| --- | ---: |
| May 2025 | NZ$92.40 |
| April 2025 | NZ$320.50 |

May spending was **NZ$228.10 lower** than April.

Two more questions to try after importing the sample:

- How much did the household spend on groceries in May 2025?
- What were the three largest outgoing totals in May 2025, grouped by merchant or transfer description?

## Connect your Akahu account

To sync your own transactions, get an App ID Token and User Access Token from your [Akahu Personal App](https://developers.akahu.nz/docs/personal-apps). From the checkout, store them in .NET User Secrets.

```sh
dotnet user-secrets set "Akahu:AppToken" "<App ID Token>" --project src/AkahuMcp.Server
dotnet user-secrets set "Akahu:UserAccessToken" "<User Access Token>" --project src/AkahuMcp.Server
```

Set `Storage__DatabasePath` in the MCP server's environment to use a separate database for live data, such as `data/akahu-live.db`. The default is `data/akahu.db` relative to the server's working directory. Restart the server, then run `health_check` followed by `sync_transactions`. The Akahu API base URL defaults to `https://api.akahu.io`.

Keep personal exports in the Git-ignored `local/` directory. Your MCP client receives tool results, so check where it processes and stores messages before querying live data.

## Development

```sh
dotnet test AkahuMCP.sln
dotnet run tools/GenerateSampleTransactions.cs
```

The generator rebuilds `sample-transactions.json` from a fictional household. It accepts an optional output path.

## License

[MIT](LICENSE)
