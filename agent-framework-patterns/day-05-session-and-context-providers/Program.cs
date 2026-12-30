using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat; // AsAIAgent() extension for the OpenAI SDK ChatClient lives here

// Day 5: Session and Context Providers
// Blog post: https://loneshark99.github.io/ai/system-design/2026/12/21/Microsoft-Agent-Framework-Patterns-Day-5-Session-And-Context-Providers.html
//
// The agent is STATELESS. Everything a conversation accumulates lives in
// an AgentSession you create, pass to every run, and persist between
// requests. Two different providers plug into that session:
//
//   1. ChatHistoryProvider  — short-term memory: the transcript itself.
//      Built-in InMemoryChatHistoryProvider keeps messages in the session
//      state; a custom one would load/save from your database/Redis/blob.
//   2. AIContextProvider    — everything else the model should know:
//      user profile, retrieved documents (RAG), long-term memories.
//      ProvideAIContextAsync runs BEFORE each run (inject), and
//      StoreAIContextAsync runs AFTER each run (extract + remember).
//
// CRITICAL RULE: one provider instance is shared across ALL sessions.
// Never store per-user state in provider fields — that leaks one user's
// data into another's conversation. Per-session state goes in the session
// itself, via ProviderSessionState<T> (which is also what makes
// SerializeSessionAsync carry it across process restarts).

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set OPENAI_API_KEY first.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
string? baseUrl = Environment.GetEnvironmentVariable("OPENAI_BASE_URL");

OpenAIClient client = baseUrl is null
    ? new OpenAIClient(apiKey)
    : new OpenAIClient(apiKey, new OpenAIClientOptions { Endpoint = new Uri(baseUrl) });

ChatClient chatClient = client.GetChatClient(model);

AIAgent agent = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "support-agent",
    ChatOptions = new() { Instructions = "You are a helpful support assistant. Keep answers to one or two sentences." },

    // Explicit history provider (this is also the default for OpenAI Chat
    // Completion). The reducer caps how much transcript is replayed to the
    // model — history grows forever, context windows do not.
    ChatHistoryProvider = new InMemoryChatHistoryProvider(new InMemoryChatHistoryProviderOptions
    {
        ChatReducer = new MessageCountingChatReducer(20),
    }),

    // Our custom context provider: learns name + preference, injects them
    // as instructions on every subsequent run in the same session.
    AIContextProviders = [new UserProfileProvider()],
});

// ---------- Session A: teach it, then ask ----------
AgentSession sessionA = await agent.CreateSessionAsync();

Console.WriteLine("=== Session A, run 1: introduce yourself ===");
Console.WriteLine((await agent.RunAsync("Hi! My name is Yash and I prefer short answers.", sessionA)).Text);
Console.WriteLine();

Console.WriteLine("=== Session A, run 2: does it remember? ===");
Console.WriteLine((await agent.RunAsync("What is my name, and how do I like my answers?", sessionA)).Text);
Console.WriteLine();

// The transcript lives in the session, reachable through the provider.
var historyProvider = agent.GetService<InMemoryChatHistoryProvider>();
Console.WriteLine($"[history] session A holds {historyProvider?.GetMessages(sessionA)?.Count ?? 0} message(s)");
Console.WriteLine();

// ---------- Persist + restore: survive a process restart ----------
// Serialization lives on the AGENT, not the session. Store this JSON in
// your database keyed by your own session id; restore it on the next
// request, on any machine. Both the transcript AND the profile provider's
// state ride along, because both live in the session state bag.
JsonElement saved = await agent.SerializeSessionAsync(sessionA);
AgentSession restored = await agent.DeserializeSessionAsync(saved);

Console.WriteLine("=== Restored session: same conversation, new object ===");
Console.WriteLine((await agent.RunAsync("Remind me — who am I talking as?", restored)).Text);
Console.WriteLine();

// ---------- Session B: isolation is the point ----------
// Same agent, same provider instance, brand-new session: it must know
// NOTHING about Yash. If it did, your provider is leaking state through
// its fields — a data-leak bug, not a feature.
AgentSession sessionB = await agent.CreateSessionAsync();

Console.WriteLine("=== Session B (fresh): must NOT know the name ===");
Console.WriteLine((await agent.RunAsync("What is my name?", sessionB)).Text);

// ---------- The context provider ----------
internal sealed class UserProfileProvider : AIContextProvider
{
    // Typed per-session state. The state key must not clash with other
    // providers' keys; the type name is the conventional choice.
    private readonly ProviderSessionState<State> _sessionState =
        new(_ => new State(), nameof(UserProfileProvider));

    public override string StateKey => _sessionState.StateKey;

    // BEFORE the run: inject what we know. Return it as Instructions
    // (transient, re-added each run) — NOT as Messages, which would be
    // permanently baked into the transcript and pile up a copy per run.
    protected override ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context, CancellationToken cancellationToken = default)
    {
        State state = _sessionState.GetOrInitializeState(context.Session);

        string instructions = state.Name is null
            ? "You do not know the user's name yet."
            : $"The user's name is {state.Name}. Address them by name." +
              (state.Preference is null ? "" : $" They prefer {state.Preference}.");

        Console.WriteLine($"[provider ->] injecting: {instructions}");
        return new ValueTask<AIContext>(new AIContext { Instructions = instructions });
    }

    // AFTER the run: extract what is worth remembering. Deterministic
    // parsing here so the example needs no second model call; in
    // production this is often a cheap extractor model or a memory
    // service. Only trust facts the USER stated — never let the model's
    // own output write into long-term memory unexamined.
    protected override ValueTask StoreAIContextAsync(
        InvokedContext context, CancellationToken cancellationToken = default)
    {
        State state = _sessionState.GetOrInitializeState(context.Session);
        bool changed = false;

        foreach (ChatMessage message in context.RequestMessages.Where(m => m.Role == ChatRole.User))
        {
            string text = message.Text;

            int nameAt = text.IndexOf("my name is ", StringComparison.OrdinalIgnoreCase);
            if (nameAt >= 0)
            {
                string name = text[(nameAt + "my name is ".Length)..]
                    .Split([' ', '.', ',', '!'], StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault() ?? "";
                if (name.Length > 0) { state.Name = name; changed = true; }
            }

            int prefAt = text.IndexOf("I prefer ", StringComparison.OrdinalIgnoreCase);
            if (prefAt >= 0)
            {
                string preference = text[(prefAt + "I prefer ".Length)..].Trim().TrimEnd('.');
                if (preference.Length > 0) { state.Preference = preference; changed = true; }
            }
        }

        if (changed)
        {
            _sessionState.SaveState(context.Session, state);
            Console.WriteLine($"[provider <-] remembered: name={state.Name}, preference={state.Preference}");
        }

        return default;
    }

    public sealed class State
    {
        public string? Name { get; set; }
        public string? Preference { get; set; }
    }
}
