# LoreMind Unity SDK

AI-powered NPC intelligence for Unity games. Give your NPCs real knowledge about your game world, unique personalities, and the ability to have dynamic conversations with players — grounded in your lore instead of making things up.

## Quick Start

### 1. Create a LoreMind Account

Sign up at [loremind.peekgames.dev](https://loremind.peekgames.dev/register). Your account includes free starter credits.

### 2. Download and Import

Download the latest `.unitypackage` from [Releases](https://github.com/peekllc/loremind-unity-sdk/releases/latest) and import it into your Unity project (drag it into your Project pane, or double-click the file).

**Requirements:** Unity 2022.3 LTS or later.

### 3. Configure API Keys

Open the Control Panel via **Window > LoreMind > Control Panel** and enter your API keys from the [LoreMind Dashboard](https://loremind.peekgames.dev/dashboard).

- **Editor Key** (`sk_editor_...`) — lets the SDK fetch your Entity Minds from the dashboard
- **Server Key** (`sk_server_...`) — for testing NPC interactions in the Unity Editor

> Server keys are stored locally in EditorPrefs for local testing only and must NEVER be included in game client builds for your own security.

### 4. Create an Entity Mind

In the [LoreMind Dashboard](https://loremind.peekgames.dev/dashboard), go to **Entity Minds > Create** and define your NPC's personality, speaking style, and knowledge scope.

### 5. Talk to Your NPC

```csharp
using Peek.LoreMind;

var npc = GetComponent<LoreMindNPC>();
var response = await npc.RespondAsync("What do you know about the dragon?");
dialogueUI.ShowText(response.response);
```

That's it. Your NPC will respond in-character, drawing from your uploaded lore and the context you provide.

## Features

- **Lore-Grounded Responses** — Upload your game's world knowledge. NPCs draw from it instead of hallucinating.
- **Context-Aware** — Pass situational context from your game (location, time, weather, nearby characters, player state) and NPCs react to it.
- **Entity Minds** — Define unique NPC personalities, speaking styles, knowledge scope, and relationships with other NPCs.
- **Long-Term Memory** — NPCs remember individual players across sessions. Memories are automatically extracted and consolidated.
- **Voice Input** — Built-in local speech-to-text via Whisper, running offline on the player's device.

## Production Architecture

During development, the SDK calls LoreMind directly using your Server API Key. **Before shipping your game, you must route NPC requests through your own backend:**

```
Your Game (Client)  →  Your Backend  →  LoreMind API
```

Your backend authenticates players with whatever existing authentication you use (Steam, other), uses a security stored LoreMind server API key, adds a `playerId` for long-term memory, and forwards requests to LoreMind. See [Backend Integration](https://www.peekgames.dev/docs/loremind-unity-sdk/backend-setup) for setup instructions and [Server Integration](https://www.peekgames.dev/docs/loremind-platform-api/server-integration) for backend code examples (Nakama, PlayFab, Node.js, Mirror).

## Documentation

### Unity SDK

| Guide | Description |
|-------|-------------|
| [Installation](https://www.peekgames.dev/docs/loremind-unity-sdk/installation) | Import the SDK and configure API keys |
| [Your First NPC](https://www.peekgames.dev/docs/loremind-unity-sdk/first-npc) | Build a talking NPC in minutes |
| [LoreMindNPC Component](https://www.peekgames.dev/docs/loremind-unity-sdk/loremind-npc) | Main NPC component reference |
| [Context System](https://www.peekgames.dev/docs/loremind-unity-sdk/context-system) | Situational awareness via RuntimeContext |
| [Voice Input](https://www.peekgames.dev/docs/loremind-unity-sdk/voice-input) | Speech-to-text with Whisper |
| [Backend Integration](https://www.peekgames.dev/docs/loremind-unity-sdk/backend-setup) | Configure the SDK for production |
| [API Reference](https://www.peekgames.dev/docs/loremind-unity-sdk/api-reference) | Complete SDK API |

### Platform & Server

| Guide | Description |
|-------|-------------|
| [Platform Overview](https://www.peekgames.dev/docs/loremind-platform-api) | Dashboard, projects, and API keys |
| [Server Integration](https://www.peekgames.dev/docs/loremind-platform-api/server-integration) | Backend code examples (Nakama, PlayFab, Node.js, Mirror) |
| [Authentication](https://www.peekgames.dev/docs/loremind-platform-api/authentication) | API key types and security model |
| [REST API Reference](https://www.peekgames.dev/docs/loremind-platform-api/api-reference) | Full REST API documentation |
| [Long-Term Memory](https://www.peekgames.dev/docs/loremind-platform-api/long-term-memory) | Per-player memory system |

## Pricing

LoreMind uses prepaid credits with no monthly subscriptions. Credits never expire.

See [pricing details](https://loremind.peekgames.dev) on the LoreMind site.

## Links

- [LoreMind Platform](https://loremind.peekgames.dev) — Dashboard, account, and billing
- [Documentation](https://www.peekgames.dev/docs/loremind-unity-sdk) — Full SDK and platform docs
- [Product Page](https://peekgames.dev/assets/loremind) — Features and overview
- [Support](https://peekgames.dev/support) — Get help
- [Privacy Policy](https://loremind.peekgames.dev/privacy)
- [Terms of Service](https://loremind.peekgames.dev/terms)

## License

This is a proprietary commercial product by [Peek, LLC](https://peekgames.dev). The SDK is free to use but requires a LoreMind account for API access. See [Terms of Service](https://loremind.peekgames.dev/terms) for usage terms.
