# LoreMind Unity SDK

AI-powered NPC intelligence for Unity games. Give your NPCs real knowledge about your game world, unique personalities, and the ability to have dynamic conversations with players, grounded in your lore instead of making things up.

## Quick Start

### 1. Get a LoreMind Account

LoreMind is invite-only right now. [Request access](https://loremind.peekgames.dev/request-access), and once you're invited, sign in at [loremind.peekgames.dev](https://loremind.peekgames.dev).

### 2. Install from Package Manager

LoreMind installs and updates through Unity's Package Manager.

1. Open **Edit > Project Settings > Package Manager**. Under **Scoped Registries**, click **+** and enter:
   - **Name:** `LoreMind`
   - **URL:** `https://registry.npmjs.org`
   - **Scope(s):** `dev.peekgames`

   Click **Save**.
2. Open **Window > Package Manager**, select **My Registries > LoreMind**, select **LoreMind**, and click **Install**. (In Unity 2022.3, choose **My Registries** in the **Packages** menu at the top left.)

Or add this to your project's `Packages/manifest.json` (keep your other dependencies):

```json
"scopedRegistries": [
  { "name": "LoreMind", "url": "https://registry.npmjs.org", "scopes": ["dev.peekgames"] }
],
"dependencies": {
  "dev.peekgames.loremind": "1.0.9"
}
```

New versions show an **Update** button in Package Manager, and **Window > LoreMind > Control Panel > Settings > Updates** checks for them too. Release notes are on the [Releases](https://github.com/peekllc/loremind-unity-sdk/releases) page. The examples are a sample: in Package Manager, select **LoreMind > Samples > Import**.

**Already using LoreMind 1.0.8 or earlier?** Download `LoreMind-Upgrade-to-Package-Manager.unitypackage` from the [latest release](https://github.com/peekllc/loremind-unity-sdk/releases/latest), import it, and click **Move to Package Manager**. Your settings, API keys, scenes and prefabs are kept.

**No access to registry.npmjs.org?** Download `dev.peekgames.loremind-<version>.tgz` from the [latest release](https://github.com/peekllc/loremind-unity-sdk/releases/latest) and use **Window > Package Manager > + > Install package from tarball**.

**Requirements:** Unity 2022.3.62f2 or later, 6000.0.58f2 or later, 6000.2.6f2 or later, or any 6000.3 release. These versions include the fix for CVE-2025-59489 ([Unity security advisory](https://unity.com/security/sept-2025-01)). If you shipped a game built with an older editor, rebuild it with a patched version and release an update.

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

Your backend authenticates players with the login system you already use (Steam, Epic, or your own), keeps your LoreMind Server API Key in its environment, adds a `playerId` for long-term memory, and forwards requests to LoreMind. See [Backend Integration](https://www.peekgames.dev/docs/loremind-unity-sdk/backend-setup) for setup instructions and [Server Integration](https://www.peekgames.dev/docs/loremind-platform-api/server-integration) for backend code examples (Nakama, PlayFab, Node.js, Mirror).

## Documentation

### Unity SDK

| Guide | Description |
|-------|-------------|
| [Installation](https://www.peekgames.dev/docs/loremind-unity-sdk/installation) | Install the SDK and configure API keys |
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

LoreMind has subscription plans. Each plan includes a monthly credit allotment, and you can buy top-up credits any time. Top-up credits never expire.

See [plans and prices](https://loremind.peekgames.dev/pricing).

## Links

- [LoreMind Platform](https://loremind.peekgames.dev): Dashboard, account, and billing
- [Documentation](https://www.peekgames.dev/docs/loremind-unity-sdk): Full SDK and platform docs
- [Product Page](https://peekgames.dev/assets/loremind): Features and overview
- [Support](https://peekgames.dev/support): Get help
- [Privacy Policy](https://loremind.peekgames.dev/privacy)
- [Terms of Service](https://loremind.peekgames.dev/terms)

## License

This is a proprietary commercial product by [Peek, LLC](https://peekgames.dev). The SDK is free to use but requires a LoreMind account for API access. See [Terms of Service](https://loremind.peekgames.dev/terms) for usage terms.
