using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
namespace QueryMind.Intelligence;

public interface ICloudChatFactory { IChatClient Open(ApprovedModel model); }
public sealed class CloudChatFactory(IHttpClientFactory clients) : ICloudChatFactory
{
    public IChatClient Open(ApprovedModel model)
    {
        if (model.Provider == "GEMINI")
        {
            var http = new Google.GenAI.Types.HttpOptions { BaseUrl = "https://generativelanguage.googleapis.com", ApiVersion = "v1beta", Timeout = 25000, RetryOptions = new() { Attempts = 1 } };
            return new Google.GenAI.Client(enterprise: false, apiKey: model.Key, httpOptions: http, clientOptions: new() { HttpClientFactory = () => clients.CreateClient("cloud-chat") }).AsIChatClient(model.Model);
        }
        var options = new OpenAIClientOptions { Endpoint = model.Endpoint, RetryPolicy = new ClientRetryPolicy(0), NetworkTimeout = TimeSpan.FromSeconds(25), Transport = new HttpClientPipelineTransport(clients.CreateClient("cloud-chat")) };
        return new OpenAIClient(new ApiKeyCredential(model.Key), options).GetChatClient(model.Model).AsIChatClient();
    }
}
public sealed class ConversationTurn
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public Guid WorkspaceId { get; set; }
    public required string UserId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public required string Question { get; set; }
    public required string Answer { get; set; }
    public string? Sql { get; set; }
}
public sealed record AgentEvent(string State, string? Detail = null);
public sealed class AgentTrace(Guid workspace, QueryMind.Data.Store db, Func<AgentEvent, Task>? publish)
{
    public async Task Emit(string state, string? detail, CancellationToken ct)
    {
        Diagnostics.Steps.Add(1, new KeyValuePair<string, object?>("state", state));
        db.Add(new QueryMind.Data.Asset { WorkspaceId = workspace, Kind = "agent-event", Title = state, Body = detail ?? "" });
        await db.SaveChangesAsync(ct);
        if (publish != null) await publish(new(state, detail));
    }
}
