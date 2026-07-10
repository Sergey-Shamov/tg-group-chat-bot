# Telegram Group Chat Bot

An AI chat bot that participates in Telegram group conversations as a **conversation partner, not an assistant**. It decides for itself when to speak, remembers what people said, and reads the room — behaving like a human peer in the chat rather than an on-demand service.

## Why

An experiment to see how an LLM-based bot can fare in group conversation without being an assistant or a yes-man.

## How it works

The bot polls the Telegram Bot API for updates, stores them per-chat, and runs a processing loop that decides when a chat is ready to be handled. An LLM agent then reads the conversation context, decides whether to participate, and — if so — composes a reply that gets sent back through Telegram.

Implemented:
- **Batched processing** — updates are grouped by inter-message timing with a configurable max wait, so the bot doesn't interrupt a fast-moving conversation.
- **Speak-or-hold decision** — the agent can choose to stay silent if the conversation doesn't call for its input.
- **Preemption on direct address** — if someone addresses the bot directly, processing is triggered immediately.
- **Deferral when chat is too active** — rapid-fire conversations cause the bot to back off and wait.
- **Chat history** — the bot stores and retrieves conversation history for context.
- **Outbox** — replies are queued and sent asynchronously.

Planned:
- **Mood** — emotional state as metrics that shape behavior.
- **Persona** — partner-not-assistant tuning: restraint, natural participation, language-matching.
- **Latency adaptation** — detect the conversation moved on; target the reply at the most relevant message.
- **History recall** — semantic search over conversation history.
- **Web search** — look up facts and knowledge externally.


## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://docs.docker.com/get-docker/) (for Postgres and observability stack)
- A Telegram bot token from [@BotFather](https://t.me/BotFather)
- Bot allowed to join group chats and read messages: Bot Settings -> **Allow Groups** on and **Secretary Mode** on
- API keys for LLM providers (OpenRouter, Groq)

### 1. Start infrastructure

```bash
docker compose -f docker/tg-group-bot/compose.yaml up -d
```

This brings up PostgreSQL (port 5432), Prometheus (port 9090), and Grafana (port 3000).

### 2. Configure keys

For example in `appsettings.json`:
```json
{
  "Telegram": {
    "BotToken": "<your-bot-token>",
    ...
  },
  "Agent": {
    "GroqApiKey": "<your-groq-key>",
    "OpenRouterApiKey": "<your-openrouter-key>",
    ...
  }
}
```

### 3. Apply database migrations

```bash
cd src/Gcb.Api
dotnet ef database update --project ../Gcb.Database
```

### 4. Run

Launch from your IDE, or:

```bash
dotnet run --project src/Gcb.Api
```

Add the bot to a group chat and see how it fares.

## Current status

The core pipeline is functional: polling → storage → processing → agent → outbox → Telegram. See [ROADMAP.md](openspec/ROADMAP.md) for detailed progress and backlog.

### Architecture

```mermaid
flowchart TD
    TA_IN((Telegram API))
    TA_OUT((Telegram API))
    
    PS[Polling service]
    US[(Updates storage &\nchat registry)]
    CML[Chat management loop]
    CPD[Chat processing decision]
    CP[Chat processing]
    CPF[Chat processing finish]
    CHS[(Chat history storage)]
    AO{Agent operations}

    TA_IN -->|Gets updates| PS
    PS -->|Writes updates,\nremoves delay| US
    
    US -->|Pulls oldest, not delayed,\nunlocked chat and locks it| CML
    CML -->|Chat ID| CPD
    US -.->|Pulls all unprocessed updates| CPD
    
    CPD -->|Decides chat too active:\nassigns delay to chat,\nunlocks it| US
    CPD -->|Decides to process now:\n- bot addressed directly\n- delay limit reached\n- chat not too active| CP
    
    CHS -->|Reads history| CP
    CP <-->|Generates response| AO
    CP --> CPF
    
    CPF -->|Releases lock and\ndeletes updates| US
    CPF -->|Stores updates to history| CHS
    CPF -->|"Sends bot message\n(if agent decided to reply)"| TA_OUT
```


```
src/
  Gcb.Api/       — host, background services (polling, processing loop, outbox worker)
  Gcb.Core/      — domain logic: agent, processing, updates, history, outbox
  Gcb.Database/  — EF Core context, migrations, Postgres stores
docker/          — compose stack: Postgres, Prometheus, Grafana
openspec/        — specs, vision, and roadmap
```

## Tech stack

| Layer | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| AI | Microsoft Agents AI, OpenAI SDK via OpenRouter / Groq |
| Telegram | Telegram.Bot SDK, long-polling |
| Database | PostgreSQL, Entity Framework Core |
| Observability | OpenTelemetry → Prometheus → Grafana |
| Resilience | Polly |

## License

Use for personal/non‑commercial purposes only; not for scams or fraud.
