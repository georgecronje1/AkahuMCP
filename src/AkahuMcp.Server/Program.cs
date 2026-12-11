using AkahuMcp.Infrastructure.DependencyInjection;
using AkahuMcp.Server.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
	Args = args,
	ContentRootPath = AppContext.BaseDirectory
});

builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddJsonFile("/run/secrets/akahu.json", optional: true, reloadOnChange: false);

builder.Logging.AddConsole(consoleLogOptions =>
{
	consoleLogOptions.LogToStandardErrorThreshold = LogLevel.Trace;
});

builder.Services.AddAkahuMcp(builder.Configuration);
builder.Services
	.AddMcpServer()
	.WithStdioServerTransport()
	.WithTools<TransactionTools>();

var host = builder.Build();
await host.Services.InitializeAkahuDatabaseAsync().ConfigureAwait(false);
await host.RunAsync().ConfigureAwait(false);
