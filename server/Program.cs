using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var flags = new List<FeatureFlag>
{
    new("flag-1", "production", "new_checkout", true, 25, new[] { new TargetRule("plan", "eq", "pro") }),
    new("flag-2", "production", "ai_assist", false, 0, Array.Empty<TargetRule>())
};

app.MapGet("/api/flags", () => Results.Ok(flags));
app.MapPatch("/api/flags/{flagId}", (string flagId, UpdateFlag input) =>
{
    var flag = flags.FirstOrDefault(item => item.Id == flagId);
    if (flag is null) return Results.NotFound();
    if (input.Enabled.HasValue) flag.Enabled = input.Enabled.Value;
    if (input.Rollout.HasValue) flag.Rollout = Math.Clamp(input.Rollout.Value, 0, 100);
    return Results.Ok(flag);
});

app.MapPost("/sdk/evaluate", (EvaluateFlag input) =>
{
    var flag = flags.FirstOrDefault(item => item.Key == input.FlagKey);
    if (flag is null || !flag.Enabled) return Results.Ok(new Evaluation(false, 0, "off"));
    var bucket = Bucket(input.FlagKey, input.UserKey);
    var targeted = flag.Rules.Any(rule => input.Attributes.TryGetValue(rule.Field, out var value) && value?.ToString() == rule.Value);
    return Results.Ok(new Evaluation(targeted || bucket < flag.Rollout, bucket, targeted ? "target_match" : "percentage_rollout"));
});

app.Run();

static int Bucket(string flagKey, string userKey)
{
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{flagKey}:{userKey}"));
    return BitConverter.ToUInt16(hash, 0) % 100;
}

class FeatureFlag(string id, string environment, string key, bool enabled, int rollout, TargetRule[] rules)
{
    public string Id { get; } = id;
    public string Environment { get; } = environment;
    public string Key { get; } = key;
    public bool Enabled { get; set; } = enabled;
    public int Rollout { get; set; } = rollout;
    public TargetRule[] Rules { get; } = rules;
}
record TargetRule(string Field, string Operator, string Value);
record UpdateFlag(bool? Enabled, int? Rollout);
record EvaluateFlag(string FlagKey, string UserKey, Dictionary<string, object?> Attributes);
record Evaluation(bool Enabled, int Bucket, string Reason);
