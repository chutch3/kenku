using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="MoveDataHandler"/>: the source and destination paths.</summary>
public record MoveDataPayload(string From, string To);

/// <summary>
/// Moves one file or folder on disk via <see cref="DataMoveService"/> — replacing the MoveFileOrFolder
/// worker (chapter renames, series-library moves, merges).
/// </summary>
public class MoveDataHandler(DataMoveService dataMoveService, ActionsContext actionsContext) : IJobHandler
{
    public const string Type = "MoveData";

    public static string PayloadFor(string from, string to) =>
        JsonSerializer.Serialize(new MoveDataPayload(from, to));

    public static string DedupKey(string to) => $"move:{to}";

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        MoveDataPayload payload = JsonSerializer.Deserialize<MoveDataPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await dataMoveService.MoveAsync(
            actionsContext, payload.From, payload.To, ct);
    }
}
