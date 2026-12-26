using System.Text.Json.Nodes;

namespace ValSettings.Core.Models;

public sealed record Backup(
    string Account, string Puuid, DateTimeOffset Created, JsonObject? Cloud, string? VideoFolder, string? VideoFile);
