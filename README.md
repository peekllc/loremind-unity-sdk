# LoreMind Unity SDK

AI-powered NPC intelligence for Unity games. Give your NPCs real knowledge about your game world, unique personalities, and the ability to have dynamic conversations with players, grounded in your lore instead of making things up.

## Quick Start

### 1. Get a LoreMind Account

LoreMind is invite-only right now. [Request access](https://loremind.peekgames.dev/request-access), and once you're invited, sign in at [loremind.peekgames.dev](https://loremind.peekgames.dev).

### 2. Install from Package Manager

LoreMind installs and updates through Unity's Package Manager, from a Git URL. [Git](https://git-scm.com/downloads) must be installed on your computer.

1. Open **Window > Package Management > Package Manager** (Unity 6000.0 and 2022.3: **Window > Package Manager**).
2. Click **+** and choose **Install package from git URL** (Unity 2022.3: **Add package from git URL**).
3. Enter this URL and click **Install** (2022.3: **Add**):

   ```
   https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind
   ```

Or add this to the `dependencies` in your project's `Packages/manifest.json`:

```json
"dev.peekgames.loremind": "https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind"
```

**Updates:** when a new version is out, **Window > LoreMind > Control Panel** shows **Update available** with a link to the release notes. To update, select **LoreMind** in Package Manager and click **Update** (if you don't see an **Update** button, open the **Manage** menu). Release notes are on the [Releases](https://github.com/peekllc/loremind-unity-sdk/releases) page. The examples are a sample: in Package Manager, select **LoreMind > Samples > Import**.

**Already using LoreMind 1.0.8 or earlier?** Download `LoreMind-Upgrade-to-Package-Manager.unitypackage` from the [latest release](https://github.com/peekllc/loremind-unity-sdk/releases/latest), import it, and click **Move to Package Manager**. Your settings, API keys, scenes and prefabs are kept.

**Requirements:** Unity 2022.3.62f2 or later, 6000.0.58f2 or later, 6000.2.6f2 or later, or 6000.3 or later. These versions include the fix for CVE-2025-59489 ([Unity security advisory](https://unity.com/security/sept-2025-01)). If you shipped a game built with an older editor, rebuild it with a patched version and release an update.

### 3. Configure API Keys

Open the Control Panel via **Window > LoreMind > Control Panel** and enter your API keys from the [LoreMind Dashboard](https://loremind.peekgames.dev/dashboard).

- **Editor Key** (`sk_editor_...`): lets the SDK fetch your Entity Minds from the dashboard
- **Server Key** (`sk_server_...`): for testing NPC interactions in the Unity Editor

> Both keys are stored in your project's `UserSettings/` folder and are never included in builds. Keep that folder out of version control. Never put the Server Key in a game client build.

### 4. Create an Entity Mind

In the [LoreMind Dashboard](https://loremind.peekgames.dev/dashboard), go to **Entity Minds > Create** and define your NPC's personality, speaking style, and knowledge scope.

### 5. Talk to Your NPC

```csharp
using Peek.LoreMind;

var npc = GetComponent<LoreMindNPC>();
var response = await npc.RespondAsync("What do you know about the dragon?");
if (response.success)
    dialogueUI.ShowText(response.response);
```

That's it. Your NPC will respond in-character, drawing from your uploaded lore and the context you provide.

## Features

- **Lore-Grounded Responses:** Upload your game's world knowledge. NPCs draw from it instead of making things up.
- **Context-Aware:** Pass situational context from your game (location, time, weather, nearby characters, player state) and NPCs react to it.
- **Entity Minds:** Define unique NPC personalities, speaking styles, knowledge scope, and relationships with other NPCs.
- **Long-Term Memory:** NPCs remember individual players across sessions. LoreMind support turns it on for your project; it is not available for projects marked Players under 18.
- **Voice Input:** Built-in local speech-to-text via Whisper, running offline on the player's device.

## Production Architecture

During development, the SDK calls LoreMind directly using your Server API Key. **Before shipping your game, you must route NPC requests through your own backend:**

```
Your Game (Client)  →  Your Backend  →  LoreMind API
```

Your backend authenticates players with the login system you already use (Steam, Epic, or your own), keeps your LoreMind Server API Key in its environment, adds a `playerId` for long-term memory, and forwards requests to LoreMind. See [Backend Integration](https://loremind.peekgames.dev/docs/unity-sdk/backend-setup) for setup instructions and [Server Integration](https://loremind.peekgames.dev/docs/api/server-integration) for backend code examples (Nakama, PlayFab, Node.js, Mirror).

**Signed players (optional):** turn on **Require Signed Players** in your project's settings, and your backend signs a short-lived token for each player's memory requests (`playerAssertion`). A leaked Server API Key alone then can't read or change a player's memories. Keep the signing secret on your backend, never in a game build. See [Signed Players](https://loremind.peekgames.dev/docs/api/signed-players).

## Documentation

### Unity SDK

| Guide | Description |
|-------|-------------|
| [Installation](https://loremind.peekgames.dev/docs/unity-sdk/installation) | Install the SDK and configure API keys |
| [Your First NPC](https://loremind.peekgames.dev/docs/unity-sdk/first-npc) | Build a talking NPC in minutes |
| [LoreMindNPC Component](https://loremind.peekgames.dev/docs/unity-sdk/loremind-npc) | Main NPC component reference |
| [Context System](https://loremind.peekgames.dev/docs/unity-sdk/context-system) | Situational awareness via RuntimeContext |
| [Voice Input](https://loremind.peekgames.dev/docs/unity-sdk/voice-input) | Speech-to-text with Whisper |
| [Backend Integration](https://loremind.peekgames.dev/docs/unity-sdk/backend-setup) | Configure the SDK for production |
| [API Reference](https://loremind.peekgames.dev/docs/unity-sdk/api-reference) | Complete SDK API |

### Platform & Server

| Guide | Description |
|-------|-------------|
| [Platform Overview](https://loremind.peekgames.dev/docs/api) | Dashboard, projects, and API keys |
| [Server Integration](https://loremind.peekgames.dev/docs/api/server-integration) | Backend code examples (Nakama, PlayFab, Node.js, Mirror) |
| [Authentication](https://loremind.peekgames.dev/docs/api/authentication) | API key types and security model |
| [REST API Reference](https://loremind.peekgames.dev/docs/api/api-reference) | Full REST API documentation |
| [Long-Term Memory](https://loremind.peekgames.dev/docs/api/long-term-memory) | Per-player memory system |
| [Signed Players](https://loremind.peekgames.dev/docs/api/signed-players) | Require your backend to sign each player for memory requests |

## Pricing

LoreMind has subscription plans. Each plan includes a monthly credit allotment, and you can buy top-up credits any time. Top-up credits never expire.

See [plans and prices](https://loremind.peekgames.dev/pricing).

## Links

- [LoreMind Platform](https://loremind.peekgames.dev): Dashboard, account, and billing
- [Documentation](https://loremind.peekgames.dev/docs/unity-sdk): Full SDK and platform docs
- [Installation](https://loremind.peekgames.dev/docs/unity-sdk/installation): Install the SDK and add your API keys
- [Support](mailto:support@peekgames.dev): Get help
- [Privacy Policy](https://loremind.peekgames.dev/privacy)
- [Terms of Service](https://loremind.peekgames.dev/terms)

## License

This is a proprietary commercial product by [Peek, LLC](https://peekgames.dev). The SDK is free to use but requires a LoreMind account for API access. See [Terms of Service](https://loremind.peekgames.dev/terms) for usage terms.
