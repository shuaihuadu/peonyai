// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class RuntimeRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, RuntimeDescriptor> _runtimes = new(StringComparer.OrdinalIgnoreCase);
    private string _selectedRuntimeId = "maf";

    public RuntimeRegistry()
    {
        this._runtimes["maf"] = new RuntimeDescriptor("maf", "Peony MAF", "builtin", true, null, []);
        this._runtimes["codex"] = new RuntimeDescriptor("codex", "Codex", "cli", IsCommandAvailable("codex"), "codex", ["exec", "--json"]);
        this._runtimes["claude"] = new RuntimeDescriptor("claude", "Claude Code", "cli", IsCommandAvailable("claude"), "claude", ["-p", "--verbose", "--output-format", "stream-json"]);
    }

    public IReadOnlyList<RuntimeDescriptor> GetAvailable()
    {
        lock (this._gate)
        {
            return [.. this._runtimes.Values.OrderBy(runtime => runtime.Id)];
        }
    }

    public RuntimeDescriptor GetSelected()
    {
        lock (this._gate)
        {
            return this._runtimes[this._selectedRuntimeId];
        }
    }

    public bool Select(string runtimeId)
    {
        lock (this._gate)
        {
            if (!this._runtimes.ContainsKey(runtimeId))
            {
                return false;
            }

            this._selectedRuntimeId = runtimeId;
            return true;
        }
    }

    private static bool IsCommandAvailable(string command)
    {
        string? pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            return false;
        }

        foreach (string directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string candidate in new[] { command, command + ".exe", command + ".cmd" })
            {
                if (File.Exists(Path.Combine(directory, candidate)))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
