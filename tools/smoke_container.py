"""Exercise the Compose sample and check that SQLite survives a second container."""

import json
import os
import select
import subprocess


def call(server, request_id, method, params):
    request = {"jsonrpc": "2.0", "method": method, "params": params}
    if request_id is not None:
        request["id"] = request_id
    server.stdin.write((json.dumps(request) + "\n").encode())
    if request_id is None:
        return None

    if not select.select([server.stdout], [], [], 30)[0]:
        raise TimeoutError(f"No MCP reply to {method}.")
    reply = json.loads(server.stdout.readline())
    if reply.get("id") != request_id or "result" not in reply:
        raise RuntimeError(f"Unexpected MCP reply to {method}: {reply!r}")
    return reply["result"]


def invoke_tool(server, name, arguments):
    result = call(server, 2, "tools/call", {"name": name, "arguments": arguments})
    if result.get("isError"):
        raise RuntimeError(f"MCP call failed: {name}: {result!r}")
    payload = json.loads(result["content"][0]["text"])
    if payload.get("success") is not True:
        raise RuntimeError(f"Tool failed: {name}: {payload!r}")
    return payload


def run_tool(compose, name, arguments):
    command = [
        *compose, "run", "--rm", "-T", "--pull", "never",
        "-e", "Logging__LogLevel__Default=Warning", "akahumcp",
    ]
    with subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, bufsize=0) as server:
        try:
            call(server, 1, "initialize", {
                "protocolVersion": "2025-11-25",
                "capabilities": {},
                "clientInfo": {"name": "container-smoke", "version": "1.0"},
            })
            call(server, None, "notifications/initialized", {})
            result = invoke_tool(server, name, arguments)
            server.stdin.close()
            if server.wait(timeout=30) != 0:
                raise RuntimeError("The MCP container did not shut down cleanly.")
            if server.stdout.read(1):
                raise RuntimeError("Unexpected stdout after the final MCP reply.")
            return result
        finally:
            if server.poll() is None:
                server.kill()


def main():
    compose = ["docker", "compose", "-f", "compose.yaml", "-p", f"akahumcp-smoke-{os.getpid()}"]
    try:
        imported = run_tool(compose, "import_transactions_from_file", {})
        if imported["importedCount"] != 613:
            raise RuntimeError("The container did not import all 613 sample transactions.")
        listed = run_tool(compose, "list_transactions", {"includeCredits": True, "limit": 1})
        if listed["totalMatches"] != 613:
            raise RuntimeError("The SQLite volume did not preserve the imported transactions.")
        print("The Compose sample imported 613 transactions and preserved them across containers.")
    finally:
        subprocess.run([*compose, "down", "--volumes"], check=True)


if __name__ == "__main__":
    main()
