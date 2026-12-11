FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ ./src/
RUN dotnet publish src/AkahuMcp.Server -c Release --no-self-contained -p:UseAppHost=false -o /out \
    && mkdir /data

FROM mcr.microsoft.com/dotnet/runtime:10.0
LABEL org.opencontainers.image.source="https://github.com/georgecronje1/AkahuMCP" \
      org.opencontainers.image.description="Local MCP server for exploring Akahu transactions" \
      org.opencontainers.image.licenses="MIT"
WORKDIR /app
COPY --from=build /out/ ./
COPY --from=build --chown=app:app /data/ ./data/
COPY sample-transactions.json LICENSE ./
USER app
ENTRYPOINT ["dotnet", "AkahuMcp.Server.dll"]
