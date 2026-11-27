# LoreMind Unity SDK — Documentation

**Version:** 1.0.11
**Publisher:** PEEK
**Website:** https://loremind.peekgames.dev

---

## Table of Contents

1. [Overview](#1-overview)
2. [Installation & Setup](#2-installation--setup)
3. [Your First NPC (Step-by-Step Tutorial)](#3-your-first-npc-step-by-step-tutorial)
4. [LoreMindNPC Component](#4-loremindnpc-component)
5. [Context System](#5-context-system)
6. [Voice Input (Optional)](#6-voice-input-optional)
7. [Backend Setup (Production)](#7-backend-setup-production)
8. [API Reference](#8-api-reference)
9. [Example Scenes](#9-example-scenes)
10. [Troubleshooting](#10-troubleshooting)
11. [Support & Links](#11-support--links)

---

## 1. Overview

Add AI-powered NPCs to your Unity game. Talk to them, and they respond with personality, knowledge, and awareness of their surroundings.

### Quick Example

```csharp
using UnityEngine;
using Peek.LoreMind;

var npc = GetComponent<LoreMindNPC>();
var response = await npc.RespondAsync("What do you know about the dragon?");
if (response.success)
    Debug.Log(response.response);
else
    Debug.LogWarning($"{response.error}: {response.message}");
```

`RespondAsync` never returns null and never throws for a failed request: a failure comes back as a response with `success = false`, an error code in `error` and no dialogue.

### What's New in 1.0.9

**What you need to do**

1. **Send game builds through your backend.** A game must never contain your Server API Key. If the transport mode is **EditorDirect**, switch to **CustomBackend** (your backend's URL) or **SetInCode** in **Window > LoreMind > Control Panel > Project** before you build. EditorDirect keeps working in the Editor. Code that creates a `DirectApiTransport` or calls `LoreService.SetServerMediatedAuth` belongs inside `#if UNITY_EDITOR || UNITY_SERVER`. See [Backend Setup](#7-backend-setup-production).
2. **Check your NPCs' Active Knowledge Tags.** Tags saved on an NPC limit it to the lore with those tags. Check them, and remove blank tags.
3. **Use https backend URLs.** Plain `http` works only for `localhost`, in the Editor and Development Builds. To test on a phone, see [Testing a Local Backend on a Phone](#testing-a-local-backend-on-a-phone).
4. **Enter your API key in each project.** Keys are saved per project. If a project's Control Panel shows no key, enter it again there.
5. **Using Dissonance for voice input?** Connect it with a custom audio provider (see [Custom Provider](#custom-provider)).

**Moving from a `.unitypackage` install?** Import `LoreMind-Upgrade-to-Package-Manager.unitypackage` from the release page first: see [Updating from a .unitypackage install](#updating-from-a-unitypackage-install).

Everything else updates automatically. The first time you open your project after updating, LoreMind runs an upgrade check: it fixes what it safely can, tells you what it changed, and lists the NPCs that have Active Knowledge Tags. Run it again from **Control Panel > Settings > Run Upgrade Check**.

**New**

- LoreMind installs from Package Manager. New versions show an **Update** button in **Window > Package Manager**, and **Control Panel > Settings > Updates** checks for them. The examples are a Package Manager sample.
- `activeKnowledgeTags` narrows the NPC's lore with every transport. Unknown tags come back in `response.metadata.warnings`, which the built-in transports show as Console warnings in the Editor and Development Builds; if none of the tags exist, the request fails with the new `UNKNOWN_KNOWLEDGE_TAGS`.
- `OnRequestFinished` fires once when a request ends, success or failure: the place to hide a "thinking" indicator. `RespondAsync` never returns null; new codes `BUSY`, `EMPTY_TEXT`, `CANCELLED`.
- Cancellation: `RespondAsync(text, cancellationToken)`, requests abort when the NPC is destroyed or Play mode ends, and the optional `ICancellableLoreMindTransport` interface.
- The server's own error messages and new codes: `FORBIDDEN`, `TERMS_NOT_ACCEPTED`, `ENTITY_MIND_NOT_FOUND`, `NOT_FOUND`, `SERVER_ERROR`, `RESPONSE_TOO_LARGE`. Custom backends get the same codes.
- `CustomBackendTransport.AuthTokenProvider` / `ConfigureRequest` send your player's session token to your backend.
- 600-second request timeouts (the first request after a period of inactivity can take minutes), and HTTP 503 `Lore unavailable` (`LORE_UNAVAILABLE`) retried after `Retry-After`. LoreMind never answers without the NPC's lore.
- Voice: just-in-time microphone permission on Android and iOS; the Whisper language setting is applied (empty keeps the WhisperManager's language). Text-only games include no microphone code.
- Transport mode **SetInCode** for games that create their transport in code.
- Editor: the Scanner skips files that look like keys and asks before uploading likely secrets.

### Two Ways to Use It

#### Editor Testing

During development, the SDK connects directly to LoreMind using a Server API Key stored locally. This lets you prototype quickly without setting up a backend.

```csharp
// Works immediately in the Editor
var response = await npc.RespondAsync("Hello!");
```

Your Server API Key is stored in Unity's per-project user settings (the `UserSettings/` folder) and is never included in builds. The Editor-only transport that uses it cannot be used in game client builds.

#### Production

When you ship your game, NPC requests route through your game server. Your server holds the API key securely and can:

- Use your authentication system (Steam, Epic, custom)
- Provide `playerId` for long-term memory
- Add custom validation and rate limiting

```
Your Game → Your Server → LoreMind API
```

See Section 7 for setup instructions.

### SDK Components

#### LoreMindNPC

The core component. Attach to any GameObject to make it conversational:

```csharp
var npc = GetComponent<LoreMindNPC>();

// Set context for better responses
npc.SetLocation("Blacksmith Shop", "Hot, smell of metal");
npc.Context.timeOfDay = "evening";

// Talk to the NPC
var response = await npc.RespondAsync("What can you forge?");
```

See Section 4 for full documentation.

#### RuntimeContext

Pass situational information to improve NPC responses:

```csharp
npc.Context.location = "Town Square";
npc.Context.timeOfDay = "dusk";
npc.Context.weather = "rainy";
npc.Context.npcMood = "cheerful";
npc.Context.playerAppearance = "battle-worn, carrying broken sword";
npc.Context.recentEvents = new[] { "Dragon spotted nearby" };
```

See Section 5 for details.

#### LocationZone

Trigger-based automatic location context. When an NPC enters a zone, their location context updates automatically:

```csharp
// Attach to a trigger collider
// NPCs entering the zone automatically know where they are
```

#### ContextTag

Mark GameObjects as perceivable by NPCs:

```csharp
// Attach to characters, items, or landmarks
// NPCs with AutoSenseNearby detect tagged entities
```

#### Voice Input

Optional voice input using local, offline speech-to-text:

- **LoreMindVoiceInput** — Speech-to-text using Whisper (local, offline)

See Section 6 for details.

### Long-Term Memory

NPCs can remember individual players across sessions:

```csharp
npc.EnableMemoryRetrieval = true; // Recall what this player told the NPC before
```

When long-term memory is turned on for your project, LoreMind stores new memories for requests that carry a `playerId`, which your backend adds from the player's verified login. LoreMind support turns long-term memory on and records the memory agreement (your project's page in the LoreMind dashboard shows the status). It is not available for projects marked **Players under 18**. While it is off, NPCs still answer, but no memories are stored or recalled.

**Requires:** Production setup with `playerId`. See Section 7.

---

## 2. Installation & Setup

Get the LoreMind Unity SDK running in your project.

### Requirements

- **Unity 2022.3.62f2 or later**, **6000.0.58f2 or later**, **6000.2.6f2 or later**, or **6000.3 or later**. These are the first versions with the fix for CVE-2025-59489, a Unity Runtime vulnerability that affects games built with older editors ([Unity security advisory](https://unity.com/security/sept-2025-01)). If you already shipped a game built with an older editor, rebuild it with a patched version (or apply Unity's patch tool) and release an update.
- **Git** installed on your computer (https://git-scm.com/downloads). Package Manager uses it to install LoreMind from its Git URL.
- **A LoreMind account**. LoreMind is invite-only right now: request access at https://loremind.peekgames.dev/request-access, and once you're invited, sign in at https://loremind.peekgames.dev

### Step 1: Install the SDK

LoreMind installs and updates through Package Manager, from a Git URL.

1. Open **Window > Package Management > Package Manager** (Unity 6000.0 and 2022.3: **Window > Package Manager**).
2. Click **+** and choose **Install package from git URL** (Unity 2022.3: **Add package from git URL**).
3. Enter this URL and click **Install** (2022.3: **Add**):

   `https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind`

Or add LoreMind to the `dependencies` in `Packages/manifest.json` yourself, and keep your other entries as they are:

```json
"dev.peekgames.loremind": "https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind"
```

The SDK is in **Packages > LoreMind** in the Project window. The first time you open the Control Panel, it creates `Assets/LoreMind/Settings/LoreMindProjectSettings.asset` (your project's settings, with factory defaults) and `Assets/LoreMind/Settings/EntityMindCache.asset` (the Entity Minds it loaded from the dashboard).

**Updates.** When a new version is out, **Window > LoreMind > Control Panel** shows **Update available** with a link to the release notes. To update, open Package Manager, select **LoreMind** and click **Update** (if you don't see an **Update** button, open the **Manage** menu). **Control Panel > Settings > Updates** checks for new versions on demand. It also checks once a day on its own and writes a Console message when there is a new version; turn **Check Once a Day** off to stop that. Release notes: https://github.com/peekllc/loremind-unity-sdk/releases

**Examples.** In Package Manager, select **LoreMind**, open **Samples**, and click **Import** next to **Examples**. Unity copies them to `Assets/Samples/LoreMind/`. The examples need Unity's UI package (`com.unity.ugui`).

#### Updating from a .unitypackage install

LoreMind 1.0.8 and earlier were imported as a `.unitypackage` into `Assets/LoreMind`. To move to Package Manager:

1. Download `LoreMind-Upgrade-to-Package-Manager.unitypackage` from https://github.com/peekllc/loremind-unity-sdk/releases/latest.
2. Import it with **Assets > Import Package > Custom Package**.
3. Click **Move to Package Manager**, then choose whether to keep the old examples.

It removes the old LoreMind scripts from your Assets folder, installs LoreMind from its Git URL, and reopens your scenes. Your settings (`Assets/LoreMind/Settings`), API keys, scenes and prefabs are kept. Changes you made to LoreMind's own scripts are not kept. The upgrade package removes itself when it is done. If you choose **Not Now**, use **Window > LoreMind > Move LoreMind to Package Manager** when you are ready. If Git is not installed, nothing is changed and the upgrade package tells you where to get Git.

To move by hand instead: close Unity, delete everything in `Assets/LoreMind` except the `Settings` folder and `Settings.meta`, add LoreMind to `Packages/manifest.json` as above, then open the project.

### Step 2: Open the Welcome Window

A Welcome window should appear automatically after import. If not, open it via **Window > LoreMind > Welcome**.

Click **Open Control Panel** to configure your API keys.

### Step 3: Configure the Control Panel

The Control Panel (**Window > LoreMind > Control Panel**) is where you configure the SDK.

#### Editor API Key

Your Editor API Key lets Unity Editor tools fetch your Entity Minds from the dashboard.

1. Go to https://loremind.peekgames.dev
2. Navigate to **Projects** > Your Project > **API Keys**
3. Create an **Editor Key** (or use existing)
4. Copy the key (starts with `sk_editor_`)
5. Paste it in the Control Panel

#### Server API Key (for Editor Testing)

For testing NPC interactions in the Editor, you need a Server API Key:

1. In the dashboard, create a **Server Key** (starts with `sk_server_`)
2. Copy and paste it in the Control Panel

> **Note:** This key is stored locally in Unity's per-project user settings and is never included in builds. For production, you will configure a backend URL instead. See Section 7.

Click **Save** when done.

#### Keep keys and lore out of version control

Add these to your project's `.gitignore` (or your VCS's ignore list):

```
# Unity per-user settings: holds your LoreMind Editor and Server API keys
/UserSettings/
# Local copy of your lore written by "Sync Lore" (Control Panel)
/.loremind/
```

Unity's standard `.gitignore` already ignores `UserSettings/`; check that yours does.

### Step 4: Create Your First Entity Mind

Before your NPCs can talk, they need a personality. Create one in the dashboard:

1. Go to https://loremind.peekgames.dev
2. Navigate to **Entity Minds** > **Create**
3. Fill in:
   - **Name**: `Test NPC`
   - **Personality**: `Friendly and helpful. Eager to answer questions.`
4. Click **Create**

### Verify Installation

Open the Control Panel (**Window > LoreMind > Control Panel**) and check:

- **Entity Minds** dropdown shows your NPCs

---

## 3. Your First NPC (Step-by-Step Tutorial)

Build a talking NPC in your Unity scene.

**Prerequisites:** Complete Section 2 (Installation & Setup) first.

### Step 1: Create an Entity Mind

Your NPC needs a personality. Create one in the dashboard:

1. Go to https://loremind.peekgames.dev
2. Click **Entity Minds** > **Create**
3. Fill in:
   - **Name**: `Innkeeper Garrick`
   - **Personality**: `Friendly tavern keeper who loves gossip. Knows everyone in town.`
4. Click **Create**

### Step 2: Add an NPC to Your Scene

1. Create a new GameObject (or select an existing character)
2. Name it `Innkeeper`
3. Add Component > **LoreMind NPC**
4. In the Inspector, select `Innkeeper Garrick` from the **Entity Mind** dropdown

### Step 3: Talk to Your NPC

Create a simple test script:

```csharp
using UnityEngine;
using Peek.LoreMind;

public class TalkToNPC : MonoBehaviour
{
    [SerializeField] private LoreMindNPC npc;

    void Start()
    {
        TestNPC();
    }

    async void TestNPC()
    {
        Debug.Log("Asking NPC a question...");

        var response = await npc.RespondAsync("Hello! What's your name?");

        if (response.success)
        {
            Debug.Log($"NPC says: {response.response}");
        }
        else
        {
            Debug.LogError($"Error {response.error}: {response.message}");
        }
    }
}
```

1. Attach this script to your Innkeeper GameObject
2. Drag the `LoreMindNPC` component to the `npc` field
3. Press **Play**
4. Check the Console for the NPC's response

### Adding Context

Context helps NPCs understand their surroundings:

```csharp
npc.SetLocation("The Rusty Anvil Tavern", "Crowded and noisy");
npc.Context.timeOfDay = "evening";

var response = await npc.RespondAsync("Is it always this busy?");
// NPC responds knowing they're in a busy tavern at night
```

See Section 5 for details.

### Quick Reference: Event-Based Pattern

If you prefer events over async/await:

```csharp
void Start()
{
    npc.OnResponseReceived.AddListener(OnNPCResponse);
    npc.OnError.AddListener(OnNPCError);
}

public void OnPlayerSpeak(string text)
{
    npc.Respond(text); // Fire and forget
}

void OnNPCResponse(string npcText)
{
    dialogueUI.ShowText(npcText);
}

void OnNPCError(string error)
{
    Debug.LogError($"NPC Error: {error}");
}
```

### Quick Reference: Checking Responses

```csharp
var response = await npc.RespondAsync("Hello!");

if (response.success)
{
    Debug.Log($"Response: {response.response}");
}
else
{
    // Never show made-up dialogue on failure: show a "try again" state instead
    Debug.LogWarning($"{response.error}: {response.message}");
}
```

---

## 4. LoreMindNPC Component

The `LoreMindNPC` component gives any GameObject conversational AI. Add it to your NPC and start talking.

### Quick Start

```csharp
var npc = GetComponent<LoreMindNPC>();
var response = await npc.RespondAsync("Hello!");
if (response.success)
    Debug.Log(response.response);
```

**Required:** Select an Entity Mind from the dropdown in the Inspector.

### Required vs Optional Settings

| Setting | Required? | What it does |
|---------|-----------|--------------|
| **Entity Mind** | **Yes** | The NPC's personality and knowledge |
| Location | No, but recommended | Where the conversation happens |
| Time of Day | No | Affects NPC responses ("It's getting late...") |
| Everything else | No | Advanced features you can add later |

**Start simple.** Just set the Entity Mind and start talking.

### Talking to Your NPC

#### Async/Await Pattern

```csharp
using UnityEngine;
using Peek.LoreMind;
using Peek.LoreMind.Cloud.Data;

public class NPCDialogue : MonoBehaviour
{
    [SerializeField] private LoreMindNPC npc;

    public async void OnPlayerInteract(string playerMessage)
    {
        var response = await npc.RespondAsync(playerMessage);

        if (response.success)
        {
            ShowDialogue(response.response);
        }
        else
        {
            HandleError(response);
        }
    }

    void ShowDialogue(string text)
    {
        // Display in your dialogue UI
        Debug.Log(text);
    }

    void HandleError(NPCResponse response)
    {
        Debug.LogWarning($"NPC error {response.error}: {response.message}");
    }
}
```

#### Event Pattern

Don't want async/await? Use Unity Events:

```csharp
void Start()
{
    npc.OnResponseReceived.AddListener(OnNPCResponse);
    npc.OnError.AddListener(OnNPCError);
}

void OnPlayerSpeaks(string text)
{
    npc.Respond(text); // Fire and forget
}

void OnNPCResponse(string npcText)
{
    dialogueUI.ShowText(npcText);
}

void OnNPCError(string error)
{
    Debug.LogError($"NPC Error: {error}");
}
```

Wire up events in the Inspector too — no code needed.

#### What Happens on Every Request

Every call to `Respond` / `RespondAsync` ends in exactly one outcome:

| Outcome | Events, in order | `RespondAsync` returns |
|---------|------------------|------------------------|
| Reply | `OnResponseReceived(text)`, `OnResponseComplete(response)`, then `OnRequestFinished(response)` | `success = true` |
| Failure (network, API error, `CONFIG_ERROR` ...) | `OnError(message)`, then `OnRequestFinished(response)` | `success = false`, `error` set |
| Empty player text | `OnRequestFinished(response)` | `EMPTY_TEXT` |
| Called while the NPC is still answering | none | `BUSY` |
| NPC destroyed (or Play mode exited) while waiting, or called on an NPC already destroyed | none | `CANCELLED` |

`OnRequestFinished` fires once per request, success or not: it is the place to hide a "thinking" indicator. Check `response.success` before showing `response.response`. `OnResponseComplete` fires only for a reply. A `BUSY` call fires no event, so it never ends the wait for the request still running. An exception thrown by one of your listeners is logged and does not change the outcome or stop the other events.

#### Checking If NPC Is Busy

The component will not send a new request while one is in progress. A second call returns a `BUSY` error without sending anything or firing events:

```csharp
if (npc.IsProcessing)
{
    Debug.Log("NPC is thinking...");
    return;
}

await npc.RespondAsync(playerInput);
```

#### Cancelling a Request

A request is cancelled automatically when the NPC is destroyed or Play mode ends. To cancel it yourself (for example when the player walks away), pass a `CancellationToken`:

```csharp
using System.Threading;

var cts = new CancellationTokenSource();
var response = await npc.RespondAsync("Tell me a long story", cts.Token);
// Elsewhere: cts.Cancel();  -> the web request is aborted and response.error is CANCELLED
```

### Adding Context

NPCs give better responses when they know where they are.

#### Location

```csharp
npc.SetLocation("The Rusty Anvil Tavern", "Crowded, late evening");

var response = await npc.RespondAsync("Is it always this busy?");
// "Aye, especially on market days! Though it's usually quieter by midnight."
```

#### Time and Weather

```csharp
npc.Context.timeOfDay = "midnight";
npc.Context.weather = "stormy";

var response = await npc.RespondAsync("Should I head out?");
// "In this storm? At this hour? I wouldn't recommend it, friend."
```

#### Custom Context

Add any game-specific context:

```csharp
npc.SetCustomContext("player_reputation", "respected");
npc.SetCustomContext("active_quest", "Find the missing merchant");

var response = await npc.RespondAsync("Need any help around here?");
// NPC references the quest and treats the player accordingly
```

### Multi-Turn Conversations

The NPC automatically remembers what you talked about:

```csharp
await npc.RespondAsync("What's your name?");
// "I'm Garrick, innkeeper here for twenty years."

await npc.RespondAsync("Twenty years? That's impressive!");
// NPC remembers what they just said
```

**Clear history when conversation ends:**

```csharp
void OnPlayerLeave()
{
    npc.ClearConversationHistory();
}
```

Otherwise the next conversation continues from where you left off.

### Context Awareness (Advanced)

#### Auto-Sense Nearby Entities

NPCs can automatically detect nearby characters and objects with `ContextTag` components:

```csharp
npc.AutoSenseNearby = true;
npc.SenseRadius = 10f; // Adjust based on your game's scale

// NPC now knows about nearby tagged entities
var response = await npc.RespondAsync("Who else is here?");
// "Besides us, there's a suspicious merchant near that altar."
```

#### Sync Global Context

Automatically sync time/weather from `GlobalContextManager`:

```csharp
npc.SyncGlobalContext = true;

// When you update global time, all synced NPCs know
GlobalContextManager.Instance.SetTimeOfDay("dusk");
```

See Section 5 for details.

### Long-Term Memory

Make NPCs remember players across play sessions:

```csharp
npc.EnableMemoryRetrieval = true; // Remember past conversations
```

When long-term memory is turned on for your project (set by LoreMind support, with the memory agreement on record; not available for projects marked **Players under 18**), LoreMind stores new memories for requests that carry a `playerId`. Your project's page in the LoreMind dashboard shows whether it is on.

**Requires:** Production setup with `playerId` provided in requests. See Section 7.

#### Signed Players

If your project requires signed players (dashboard: your project's **Settings > Signed Players**), every memory request needs a short-lived token that your game's server signed for the player. Usually your backend adds it to the request before forwarding it (see [Signed Players for Your Backend](#signed-players-for-your-backend)). If your backend hands the token to the game instead, pass it to the NPC:

```csharp
// The token comes from your game's backend, which signed it for this player
npc.PlayerAssertion = await myBackend.GetLoreMindPlayerTokenAsync();
var response = await npc.RespondAsync(playerText);
```

`PlayerAssertion` is sent as `playerAssertion` with every request until you change it, and is never saved with the scene. A token is valid for at most 1 hour, so replace it with a fresh one from your server before it expires: for example, get a new one for each conversation, or when a request fails with `PLAYER_ASSERTION_INVALID`. Never put the signing secret in your game build: only your server signs tokens. Without a valid token, memory requests fail with `PLAYER_ASSERTION_REQUIRED` or `PLAYER_ASSERTION_INVALID` (see [Error Codes](#error-codes)).

### Limiting What an NPC Knows

`ActiveKnowledgeTags` narrows which of the Entity Mind's lore tags the NPC uses for the next requests (for example, only what the NPC knows in Act 1). It can only restrict, never expand, what the Entity Mind can access:

```csharp
npc.ActiveKnowledgeTags = new[] { "act1", "village" };
```

At most 50 tags of at most 100 characters each, none of them empty or whitespace; anything else is reported as `VALIDATION_ERROR` without sending. Tags the Entity Mind does not have are ignored and listed in `response.metadata.warnings` (shown as Console warnings in the Editor and Development Builds, whatever the Log Level). If none of the tags exist on the Entity Mind, the request fails with `UNKNOWN_KNOWLEDGE_TAGS` (no reply, no credits used): the NPC never answers without lore. Set it to `null` to use all of the mind's tags again.

### Custom Transport (Advanced)

For advanced scenarios, you can override how requests are sent using custom transports.

#### SetTransport

Inject a custom transport implementation:

```csharp
// Use a custom transport for this NPC
npc.SetTransport(myCustomTransport);
```

#### Transport Property

Access the current transport for debugging or logging:

```csharp
var currentTransport = npc.Transport;
Debug.Log($"Using transport: {currentTransport.GetType().Name}");
```

#### Transport Events

Monitor request/response flow for debugging:

```csharp
npc.Transport.OnRequestSending += request =>
{
    Debug.Log($"Sending request: {request.text}");
};

npc.Transport.OnResponseReceived += response =>
{
    Debug.Log($"Received response: {response.response}");
};

npc.Transport.OnTransportError += error =>
{
    Debug.LogError($"Transport error: {error.Message}");
};
```

Most developers will not need custom transports. The SDK automatically handles:

- **Editor testing** — Uses your Server API Key stored locally
- **Production builds** — Routes through your configured backend URL

See Section 7 for production setup.

### API Summary

#### Properties

```csharp
// Required
string EntityMindId { get; set; }

// Configuration
RuntimeContext Context { get; set; }

// State
bool IsProcessing { get; }
string LastResponse { get; }
NPCResponse LastResponseData { get; }
int ConversationHistoryCount { get; }

// Context awareness
bool AutoSenseNearby { get; set; }
bool SyncGlobalContext { get; set; }
float SenseRadius { get; set; }
LayerMask SenseLayers { get; set; }

// Memory (requires playerId in production)
bool EnableMemoryRetrieval { get; set; }
string PlayerAssertion { get; set; } // signed players: token from your server

// Lore scope
string[] ActiveKnowledgeTags { get; set; }

// Transport (advanced)
ILoreMindTransport Transport { get; }
```

#### Methods

```csharp
// Core
Task<NPCResponse> RespondAsync(string playerText)
Task<NPCResponse> RespondAsync(string playerText, CancellationToken cancellationToken)
void Respond(string playerText)
void ClearConversationHistory()

// Context
void SetLocation(string location, string details = null)
void SetCustomContext(string key, string value)
string GetCustomContext(string key)
void RemoveCustomContext(string key)

// Transport (advanced)
void SetTransport(ILoreMindTransport transport)
```

#### Events

```csharp
UnityEvent<string> OnResponseReceived       // reply text (success only)
UnityEvent<NPCResponse> OnResponseComplete  // full response (success only)
UnityEvent<string> OnError                  // failure message (failures only)
UnityEvent<NPCResponse> OnRequestFinished   // every request, success or failure, exactly once (not BUSY)

// Transport events (subscribe via npc.Transport)
// npc.Transport.OnRequestSending += Action<NPCRespondRequest>
// npc.Transport.OnResponseReceived += Action<NPCResponse>
// npc.Transport.OnTransportError += Action<Exception>
```

---

## 5. Context System

Give your NPCs situational awareness.

### Quick Start

Most games only need basic context. Set location and time:

```csharp
using Peek.LoreMind;

var npc = GetComponent<LoreMindNPC>();
npc.SetLocation("Blacksmith Shop");
npc.Context.timeOfDay = "evening";
```

That's it. For automatic location updates and advanced features, read on.

### Context Layers

The context system has three layers:

1. **Manual Context** — Set directly on `LoreMindNPC.Context`
2. **Automatic Sensing** — Detect nearby entities with `LocationZone` and `ContextTag`
3. **Global Context** — Shared world state via `GlobalContextManager`

### RuntimeContext

The `RuntimeContext` class holds situational information for NPC responses.

```csharp
using Peek.LoreMind;

var npc = GetComponent<LoreMindNPC>();

npc.Context.location = "The Rusty Anvil Tavern";
npc.Context.timeOfDay = "evening";
npc.Context.atmosphere = "festive";
npc.Context.npcMood = "cheerful";
```

#### Available Fields

**Location**

- `location` — Where the conversation happens (e.g., "The Rusty Tavern")
- `locationDetails` — Additional description (e.g., "Crowded, dim lighting")

**Environment**

- `timeOfDay` — dawn, morning, midday, afternoon, dusk, evening, night, midnight
- `weather` — clear, rainy, stormy, foggy, snowing
- `atmosphere` — peaceful, tense, festive, eerie, somber

**Surroundings**

- `nearbyCharacters` — Array of visible character names
- `nearbyObjects` — Array of notable objects

**Situation**

- `situation` — Current interaction type (shopping, combat, exploring)
- `recentEvents` — Recent game events the NPC would know about

**NPC State**

- `npcMood` — cheerful, suspicious, nervous, tired, angry
- `npcActivity` — What the NPC is doing (smithing, patrolling, tending bar)

**Player Observation**

- `playerAppearance` — What the NPC sees (battle-worn, well-equipped, wounded)
- `playerReputation` — How the NPC views the player (trusted ally, stranger, enemy)
- `playerVisibleItems` — Notable items the player is carrying

**Custom**

- `SetCustom(key, value)` — Key-value pairs for game-specific context

#### Example: Blacksmith Context

```csharp
void OnPlayerEnterShop()
{
    npc.SetLocation("Blacksmith Shop", "Hot, smell of coal and metal");
    npc.Context.npcActivity = "hammering at the forge";
    npc.Context.playerAppearance = "carrying a damaged sword";
}

async void OnPlayerSpeak(string text)
{
    var response = await npc.RespondAsync(text);
    // NPC responds aware of the shop and damaged sword
}
```

### LocationZone

Trigger-based zones that automatically update NPC location context.

#### Setup

1. Create a GameObject in your scene
2. Add a trigger Collider (Box, Sphere, etc.)
3. Add Component > **LoreMind > Location Zone**
4. Configure location name and details

#### Configuration

| Field | Description |
|-------|-------------|
| **Location Name** | Name shown to NPCs (e.g., "The Rusty Anvil Tavern") |
| **Location Details** | Additional context (e.g., "Crowded, smoky") |
| **Weather** | Override weather for this zone |
| **Atmosphere** | Override atmosphere for this zone |
| **Priority** | For overlapping zones, higher wins |
| **Clear On Exit** | Clear location when NPC leaves |

#### Example: Tavern Zone

```
Location Name: "The Rusty Anvil Tavern"
Location Details: "Crowded and loud, smell of ale and roasted meat"
Atmosphere: "rowdy"
```

When an NPC enters this zone, their context auto-updates:

```csharp
// After NPC enters zone:
npc.Context.location == "The Rusty Anvil Tavern"
npc.Context.locationDetails == "Crowded and loud..."
npc.Context.atmosphere == "rowdy"
```

#### Overlapping Zones

When zones overlap, priority determines the winner:

```csharp
// Zone A: "Town Square" (Priority: 0)
// Zone B: "Festival Grounds" (Priority: 10)

// NPC enters both → "Festival Grounds" wins (higher priority)
```

#### Nested Zones Pattern

Use nested zones for hierarchical locations:

```
Outer zone: "Castle Grounds" (Priority: 0)
Inner zone: "Throne Room" (Priority: 10)

NPC in throne room → "Throne Room"
NPC in courtyard → "Castle Grounds"
```

### ContextTag

Mark GameObjects as perceivable by NPCs. When auto-sensing is enabled, NPCs detect nearby ContextTags.

#### Setup

1. Select a GameObject you want NPCs to perceive
2. Add Component > **LoreMind > Context Tag**
3. Set Display Name and Category

#### Configuration

| Field | Description |
|-------|-------------|
| **Display Name** | How this appears to NPCs (e.g., "Suspicious hooded figure") |
| **Category** | Character, Object, Item, or Landmark |
| **Details** | Additional description when NPC is close |
| **Details Radius** | Distance within which details are visible |

#### Categories

```csharp
ContextCategory.Character  // NPCs, creatures, enemies
ContextCategory.Object     // Furniture, decorations, containers
ContextCategory.Item       // Weapons, tools, consumables
ContextCategory.Landmark   // Buildings, monuments, natural features
```

#### Example Tags

**Suspicious Character:**

```
Display Name: "Hooded figure"
Category: Character
Details: "Covered in dried blood, carries a strange amulet"
Details Radius: 3.0
```

**Quest Item:**

```
Display Name: "Enchanted sword"
Category: Item
Details: "Blade shimmers with frost magic"
Details Radius: 0 (always show details)
```

#### Enabling Auto-Sensing

```csharp
npc.AutoSenseNearby = true;
npc.SenseRadius = 10f; // Adjust based on your game's scale
// Create these layers in Edit > Project Settings > Tags and Layers
npc.SenseLayers = LayerMask.GetMask("Characters", "Items");
```

The NPC now auto-detects tagged entities:

```csharp
await npc.RespondAsync("Who else is here?");
// "Besides us, there's a suspicious merchant near that ancient altar."
```

#### Manual Sensing

Query detected entities directly:

```csharp
IReadOnlyCollection<ContextTag> nearby = npc.NearbyEntities;

foreach (var entity in nearby)
{
    Debug.Log($"Detected: {entity.DisplayName} ({entity.Category})");
}
```

### GlobalContextManager

Singleton for shared world state affecting all NPCs. No setup required — the instance is created automatically on first access.

#### Usage

```csharp
var global = GlobalContextManager.Instance;

// Time of day
global.SetTimeOfDay("dusk");

// World events
global.AddWorldEvent("The king has been assassinated");
global.AddWorldEvent("Refugees are fleeing the northern border");

// Custom context
global.SetCustom("war_status", "active");
```

#### Syncing with NPCs

Enable `SyncGlobalContext` on NPCs to auto-sync:

```csharp
npc.SyncGlobalContext = true;

// Now when you update global time, all synced NPCs know:
GlobalContextManager.Instance.SetTimeOfDay("dusk");
```

Local context always takes priority over global context.

#### Event Subscription

React to global changes:

```csharp
GlobalContextManager.Instance.OnContextChanged += () =>
{
    Debug.Log("Global context changed!");
};
```

### Custom Context Providers

Integrate your game systems via `INpcContextProvider`. Quest systems, AI controllers, and inventory can provide context on-demand.

#### Implementation

```csharp
using UnityEngine;
using Peek.LoreMind.Context;

public class QuestContextProvider : MonoBehaviour, INpcContextProvider
{
    public NpcContextData GetCurrentContext()
    {
        // Called just before NPC makes an API request
        return new NpcContextData
        {
            situation = GetCurrentSituation(),
            npcMood = GetNPCMood(),
            playerReputation = GetPlayerReputation(),
            recentEvents = GetRecentQuestEvents()
        };
    }

    private string GetCurrentSituation()
    {
        var quest = QuestManager.ActiveQuest;
        if (quest != null && quest.IsObjectiveActive("talk_to_innkeeper"))
            return "player_seeking_information";
        return null;
    }

    private string GetPlayerReputation()
    {
        int rep = FactionSystem.GetReputation("Innkeepers");
        if (rep > 75) return "trusted friend";
        if (rep > 25) return "known patron";
        if (rep < -25) return "troublemaker";
        return "stranger";
    }
}
```

#### Setup

1. Attach the provider to the same GameObject as `LoreMindNPC`
2. The NPC calls `GetCurrentContext()` automatically before each request
3. Returned data merges with existing context

### Context Layering

Context is gathered from multiple sources and merged:

- **Manual context** (set directly on `npc.Context`)
- **LocationZone** (trigger-based, auto-updates)
- **GlobalContextManager** (if `SyncGlobalContext` enabled)
- **Auto-sensing** (if `AutoSenseNearby` enabled)
- **Custom providers** (if `INpcContextProvider` attached)

More specific context (manual settings, current location) takes precedence over general context (global settings).

### Best Practices

#### Only Send Relevant Context

```csharp
// BAD: Too much irrelevant context
npc.Context.playerVisibleItems = InventorySystem.GetAllItems(); // 50 items

// GOOD: Only notable items
npc.Context.playerVisibleItems = new[] { "Royal insignia", "Wanted poster" };
```

#### Update Context Just-In-Time

Update right before conversations, not every frame:

```csharp
void OnPlayerInteract()
{
    npc.Context.playerAppearance = GetPlayerAppearance();
    npc.Context.playerReputation = GetPlayerReputation();
    StartDialogue();
}
```

#### Use LocationZones for Static Areas

Set up once in the scene, NPCs auto-update. Better than manually setting location for every NPC.

#### Use GlobalContextManager for Time/Weather

```csharp
// BAD: Update each NPC
foreach (var npc in allNPCs)
    npc.Context.timeOfDay = "evening";

// GOOD: Update global state once
GlobalContextManager.Instance.SetTimeOfDay("evening");
// NPCs with SyncGlobalContext=true auto-sync
```

#### Limit Event History

```csharp
// BAD: Too many events
npc.Context.recentEvents = EventLog.GetAll(); // 100 events

// GOOD: Most recent, relevant events
// Choose a count that balances context with token usage
npc.Context.recentEvents = EventLog.GetRecent(maxRecentEvents);
```

---

## 6. Voice Input (Optional)

Let players speak to NPCs instead of typing. Voice input is **optional** — `LoreMindNPC` works without it.

### Overview

The SDK includes built-in support for **Whisper** via whisper.unity, a local speech-to-text engine. You can also bring your own STT solution by implementing the `ISpeechToTextProvider` interface.

| Option | Type | Notes |
|--------|------|-------|
| **Whisper** | Local | Free, offline, multi-language |
| **Custom** | Any | Implement `ISpeechToTextProvider` |

### Using Whisper (Built-in)

#### Prerequisites

- **whisper.unity** package (installed via UPM)

#### 1. Install whisper.unity

1. Open **Window > Package Manager**
2. Click **+ > Add package from git URL**
3. Paste: `https://github.com/Macoron/whisper.unity.git?path=/Packages/com.whisper.unity#529a628a915a97799e89e061af9cb7c71407124d`
4. Click **Add**

Use this exact URL (whisper.unity 1.4.0). The `LOREMIND_WHISPER` define is set automatically by the SDK's assembly definitions (a Version Define) when the package is installed; you do not add it to Player Settings.

#### Whisper models

Download a model in **Control Panel > Voice**. Models come from a pinned revision of the `ggerganov/whisper.cpp` repository on Hugging Face and are checked by size and SHA-256 before they are placed in `StreamingAssets/Whisper`; a file that does not match is deleted. If you download a model manually, use the same revision.

> **Security note:** whisper.unity 1.4.0 bundles whisper.cpp 1.7.5, which has known vulnerabilities in model loading and audio processing that are fixed in later whisper.cpp releases. Use only the models downloaded in **Control Panel > Voice**, feed Whisper only audio recorded on the player's own device, and do not let players load model files of their own.

#### 2. Enable in Project Settings

1. Open **Window > LoreMind > Control Panel**
2. Go to **Voice** tab
3. Enable **Speech-to-Text**
4. Set **STT Provider** to **Whisper**
5. Optionally set **Language Code** (e.g., "en" for English, "auto" to detect it). It is applied to the scene's `WhisperManager` at startup. It is empty by default, which keeps the `WhisperManager`'s own setting.

### Quick Setup

#### Add the Component

1. Create a GameObject (or use your Player)
2. Add Component > **LoreMind > Voice > Voice Input**

The component auto-adds required dependencies:

- `MicrophoneInputHandler` — Captures audio
- `SpeechCaptureController` — Manages recording and transcription

#### Wire to NPC

**Option A: Inspector**

Set **Target NPC** to your `LoreMindNPC` component. Transcriptions automatically trigger NPC responses.

**Option B: Code**

```csharp
voiceInput.OnTranscription.AddListener(text =>
{
    npc.Respond(text);
});
```

### Capture Modes

#### Push-to-Talk (Default)

Player holds a key to record, releases to transcribe:

```csharp
voiceInput.PushToTalk = true;
voiceInput.PushToTalkKey = KeyCode.V;
```

#### Manual Mode

Control capture from code:

```csharp
voiceInput.PushToTalk = false;

// Start/stop manually
voiceInput.StartCapture();
voiceInput.StopCapture();

// Or capture for a specific duration (adjust based on expected speech length)
string text = await voiceInput.CaptureAndTranscribeAsync(maxDuration);
// text is what was recognized in THIS capture, or null if nothing was
```

Every finished capture ends in exactly one of: `OnTranscription` (text recognized), `OnError` (nothing recognized, or speech-to-text failed), or nothing at all for recordings shorter than **Min Recording Seconds** (accidental taps). Voice input is ready for the next capture in every case.

### Complete Example

```csharp
using UnityEngine;
using UnityEngine.UI;
using Peek.LoreMind;
using Peek.LoreMind.Voice;

public class VoiceNPCDemo : MonoBehaviour
{
    [SerializeField] private LoreMindNPC npc;
    [SerializeField] private LoreMindVoiceInput voiceInput;

    [Header("UI")]
    [SerializeField] private GameObject recordingIndicator;
    [SerializeField] private Text subtitleText;

    void Start()
    {
        // Configure
        voiceInput.PushToTalk = true;
        voiceInput.PushToTalkKey = KeyCode.V;

        // Wire up events
        voiceInput.OnCaptureStarted.AddListener(() =>
        {
            recordingIndicator.SetActive(true);
            subtitleText.text = "Listening...";
        });

        voiceInput.OnCaptureStopped.AddListener(() =>
        {
            recordingIndicator.SetActive(false);
            subtitleText.text = "Processing...";
        });

        voiceInput.OnTranscription.AddListener(text =>
        {
            subtitleText.text = $"You: {text}";
            npc.Respond(text);
        });

        voiceInput.OnError.AddListener(error =>
        {
            subtitleText.text = $"Error: {error}";
            recordingIndicator.SetActive(false);
        });

        // Show NPC response
        npc.OnResponseReceived.AddListener(response =>
        {
            subtitleText.text = $"NPC: {response}";
        });
    }
}
```

### Configuration

#### Capture Settings

| Setting | Description | Default |
|---------|-------------|---------|
| **Max Recording Seconds** | Auto-stop after this duration | 10s |
| **Min Recording Seconds** | Discard shorter recordings | 0.3s |

#### Auto-Response Settings

| Setting | Description | Default |
|---------|-------------|---------|
| **Target NPC** | NPC to send transcriptions to | None |
| **Minimum Text Length** | Discard shorter transcriptions | 3 chars |

### Events

```csharp
// Capture lifecycle
voiceInput.OnCaptureStarted.AddListener(() => ShowRecordingUI());
voiceInput.OnCaptureStopped.AddListener(() => HideRecordingUI());

// Results
voiceInput.OnTranscription.AddListener(text => HandlePlayerSpeech(text));
voiceInput.OnError.AddListener(error => ShowErrorMessage(error));
```

### Audio Providers

#### UnityMicrophone (Default)

Uses Unity's built-in `Microphone` class. It is compiled into your game only when voice input can be used: when whisper.unity is installed (`LOREMIND_WHISPER`, automatic), or when you add the `LOREMIND_MICROPHONE` scripting define yourself (for example to capture audio for your own speech-to-text). Text-only games therefore never reference the `Microphone` class, so Unity does not add the Android `RECORD_AUDIO` permission and iOS does not need a microphone usage description. Not available on WebGL. If your scenes or prefabs use the voice components without whisper.unity, the upgrade check adds `LOREMIND_MICROPHONE` for you.

#### Microphone Permission (Android, iOS)

`MicrophoneInputHandler` asks for microphone permission just before it first starts recording (Android: `Permission.RequestUserPermission`, iOS: `Application.RequestUserAuthorization`). On iOS, also fill in **Player Settings > Other Settings > Microphone Usage Description**.

If the player denies it, voice input stays off and `MicrophoneInputHandler.OnMicrophonePermissionDenied` fires, so you can explain why voice needs the microphone. Recording starts automatically when the app regains focus with the permission granted (for example after the player enabled it in the system settings). Regaining focus never asks again: only `RetryMicrophone()` shows the permission dialog again (on Android 11 and later a second denial is final, so ask only after explaining why). `MicrophoneInputHandler.IsMicrophonePermissionDenied` tells you the current state. Disabling the component releases the microphone and stops a start still waiting for the dialog; enabling it starts recording again.

#### Custom Provider

To feed audio from another source (a VoIP SDK such as Dissonance, FMOD, Wwise, a file), implement `IAudioProvider` and expose it through an `AudioProviderComponent`, then set the handler's **Provider Type** to **Custom Component** and assign your component:

```csharp
using UnityEngine;
using Peek.LoreMind.Audio;

public class MyAudioProviderComponent : AudioProviderComponent
{
    public override IAudioProvider CreateProvider(int sampleRate, int lengthSeconds)
    {
        return new MyAudioProvider();
    }
}

public class MyAudioProvider : IAudioProvider
{
    public string ProviderName => "MyProvider";
    public string DeviceName => null;
    public AudioClip AudioClip { get; private set; }
    public int SampleRate { get; private set; }
    public int Channels => 1;
    public bool IsActive { get; private set; }

    public bool Initialize(int sampleRate, int lengthSeconds) { /* ... */ }
    public bool Start() { /* ... */ }
    public void Stop() { /* ... */ }
    public int GetCurrentPosition() { /* ... */ }
    public bool GetAudioData(float[] samples, int offsetSamples) { /* ... */ }
    public void Dispose() { /* ... */ }
    public string[] GetAvailableDevices() => new string[0];
    public bool SetDevice(string deviceName) => false;
    public string GetCurrentDevice() => null;
}
```

> **Dissonance:** use a custom provider as shown above.

### Custom STT Provider

If you prefer a different speech-to-text solution, implement the `ISpeechToTextProvider` interface:

```csharp
using Peek.LoreMind.Services;
using System.Threading.Tasks;

public class MyCustomSTT : ISpeechToTextProvider
{
    public string ProviderName => "MyCustomSTT";
    public bool IsReady { get; private set; }

    public async Task<bool> InitializeAsync()
    {
        // Initialize your STT engine
        IsReady = true;
        return true;
    }

    public async Task<string> TranscribeAsync(
        float[] audioData,
        int sampleRate,
        int channels)
    {
        // Transcribe audio using your STT engine
        // audioData: raw float samples
        // sampleRate: typically 16000 for STT
        // channels: 1 for mono, 2 for stereo

        // Return transcribed text
        return "transcribed text";
    }

    public void Dispose()
    {
        // Clean up resources
    }
}
```

### Best Practices

#### Provide Visual Feedback

Always show recording and processing states:

```csharp
voiceInput.OnCaptureStarted.AddListener(() => recordingIcon.SetActive(true));
voiceInput.OnCaptureStopped.AddListener(() =>
{
    recordingIcon.SetActive(false);
    processingIcon.SetActive(true);
});
voiceInput.OnTranscription.AddListener(text => processingIcon.SetActive(false));
```

#### Display Transcriptions

Show players what was heard:

```csharp
voiceInput.OnTranscription.AddListener(text =>
{
    subtitleText.text = $"You: {text}";
});
```

#### Offer Both Voice and Text

```csharp
// Voice input
voiceInput.OnTranscription.AddListener(SendToNPC);

// Text input
textInput.onEndEdit.AddListener(SendToNPC);

void SendToNPC(string playerInput)
{
    if (!string.IsNullOrEmpty(playerInput))
        npc.Respond(playerInput);
}
```

---

## 7. Backend Setup (Production)

Before shipping your game, you must route NPC requests through your backend. This section explains why and how to configure the SDK.

### Why You Need a Backend

During development, the SDK calls LoreMind directly using your Server API Key stored in per-project user settings. This is convenient for prototyping but **not safe for production**.

#### The Problem with Direct Calls

If you ship a game that calls LoreMind directly:

1. **Your API key is in the build** — Anyone can extract it
2. **No player identification** — Cannot use long-term memory
3. **No custom rate limiting** — Cannot control per-player usage
4. **No audit trail** — Cannot track who is making requests

#### The Backend Pattern

Instead, your game calls your backend, and your backend calls LoreMind:

```
┌─────────────┐     ┌─────────────────┐     ┌─────────────────┐
│  Your Game  │ --> │  Your Backend   │ --> │  LoreMind API   │
│  (Client)   │     │  (adds API key) │     │                 │
└─────────────┘     └─────────────────┘     └─────────────────┘
```

Your backend:

1. **Authenticates players** — Verifies the player's session token from your login (Steam, Epic, PlayFab, custom)
2. **Derives the player ID from that token** — Never from the request body
3. **Limits each player's requests** — LoreMind's limits are per project, not per player
4. **Adds the API key** — Stored securely in environment variables
5. **Forwards to LoreMind** — And returns the response to your game

> **Breaking change in 1.0.9:** `DirectApiTransport` and `LoreService.SetServerMediatedAuth` (which send a Server API key) no longer exist in game client builds. They compile only in the Editor and in Dedicated Server builds (`UNITY_SERVER`). A build in **EditorDirect** mode fails with an explanation, unless it is a Dedicated Server build. Game clients use **Custom Backend**.

### Before You Start

You need:

1. **A working NPC in the Editor** — Complete Sections 2 and 3 first
2. **A game backend** — PlayFab, Firebase, Nakama, or custom server
3. **Backend code that calls LoreMind** — See the Server Integration guide at https://loremind.peekgames.dev/docs/api

### Configuring the SDK

#### Step 1: Set Up Your Backend Endpoint

Your backend needs an endpoint that:

1. Receives NPC requests from your game (over HTTPS)
2. Verifies the player's session token (see [Sending the Player's Session Token](#sending-the-players-session-token))
3. Adds your LoreMind API key and the player ID from the token
4. Forwards to `https://loremind.peekgames.dev/api/loremind/v1/npc/interact`
5. Returns LoreMind's status code, body and `Retry-After` header unchanged

#### Step 2: Configure the SDK

1. Open **Window > LoreMind > Control Panel**
2. Set **Transport Mode** to **Custom Backend**
3. Enter your **Backend URL** (e.g., `https://api.yourgame.com/api/npc/interact`). Release builds require `https`; a `localhost` URL is only accepted in Development Builds.
4. Click **Save**

The SDK will now route all NPC requests to your backend instead of calling LoreMind directly.

#### Step 3: Test in a Build

1. Create a development build
2. Run it and test NPC interactions
3. Verify requests go through your backend (check server logs)
4. Verify responses work correctly

#### Testing a Local Backend on a Phone

A Development Build accepts plain `http` only to `localhost` (the device itself). A LAN address of your computer, such as `http://192.168.1.20:3000`, is refused even in Development Builds, because the player's session token would cross the network unencrypted.

- **Android:** connect the device over USB and run `adb reverse tcp:3000 tcp:3000` (use your backend's port). Then `http://localhost:3000` on the device reaches port 3000 on your computer, so set the Backend URL to that. See `reverse` in the [adb documentation](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/docs/user/adb.1.md).
- **iOS, or without USB:** expose your local backend through an `https` tunnel and use its `https` URL.

### What Your Backend Receives

The SDK sends this JSON to your backend:

```json
{
  "text": "Hello, what's your name?",
  "entityMindId": "em_innkeeper_garrick",
  "memory": { "retrieve": true },
  "context": {
    "location": "The Rusty Anvil Tavern",
    "timeOfDay": "evening",
    "nearbyCharacters": ["Mysterious stranger"]
  },
  "conversationHistory": [
    { "role": "user", "content": "Good evening." },
    { "role": "assistant", "content": "Evening, traveler. Ale or a room?" }
  ],
  "activeKnowledgeTags": ["act1", "village"]
}
```

Only the fields that are set are sent. `context` carries any of LoreMind's context fields; custom context entries are folded into the single `context.custom` string as `key: value` pairs separated by ` | `. `conversationHistory` holds at most the last 50 messages (each at most 10,000 characters), and `activeKnowledgeTags` at most 50 tags. The request also carries the header `Authorization: Bearer <player session token>` when you set up the token hook below.

Your backend should:

1. Verify the session token and reject the request (401) if it is missing or invalid
2. Set `playerId` from the verified token (e.g., Steam ID, account ID). **Ignore any `playerId` in the body**: anything a game client sends can be forged
3. Apply a per-player rate limit, and optionally allow only the `entityMindId` values your game uses
4. Add the `Authorization: Bearer YOUR_SERVER_API_KEY` header (the key from an environment variable)
5. Forward the JSON to LoreMind and return its status, body and `Retry-After` header unchanged

#### Sending the Player's Session Token

`CustomBackendTransport` can attach your player's session token (from your login system) to every request. Set a token provider once, for example after login:

```csharp
using Peek.LoreMind.Cloud;

// For every CustomBackendTransport the SDK creates (Control Panel mode)
CustomBackendTransport.DefaultAuthTokenProvider = async () =>
{
    return await MyLogin.GetSessionTokenAsync(); // refresh it here if it expires
};
```

The token is sent as `Authorization: Bearer <token>`. The provider is called before every attempt, so it can refresh an expired token. If it returns nothing or throws, the request is not sent and fails with `AUTH_FAILED`. For other headers (an API gateway key, a game version), use `ConfigureRequest`:

```csharp
var transport = new CustomBackendTransport("https://api.yourgame.com/api/npc/interact")
{
    AuthTokenProvider = () => MyLogin.GetSessionTokenAsync(),
    ConfigureRequest = request => request.SetRequestHeader("X-Game-Version", Application.version)
};
npc.SetTransport(transport);
```

Redirects are not followed: use your backend's final URL.

#### Dedicated Server Builds

If your NPC conversations run on a Unity Dedicated Server (`UNITY_SERVER`), the server may call LoreMind directly with `DirectApiTransport`. Read the key from the server's environment, never from a file in the build:

```csharp
#if UNITY_SERVER
var key = System.Environment.GetEnvironmentVariable("LOREMIND_SERVER_API_KEY");
npc.SetTransport(new DirectApiTransport("https://loremind.peekgames.dev/api/loremind/v1", key, playerIdFromYourAuth));
#endif
```

One transport serves one default player. When one server NPC talks to many players, either give each conversation its own `DirectApiTransport`, or call the transport yourself and set `request.playerId` on each request (from your own authenticated session): a `playerId` already on the request is kept. Set the transport mode to **SetInCode** so the build check does not warn.

If your project requires signed players, also set `request.playerAssertion` on each memory request to a token signed for that `playerId` (see [Signed Players for Your Backend](#signed-players-for-your-backend)).

### Timeouts and Slow First Replies

The first NPC request after a period of inactivity can take minutes. Size your backend for the worst case, not the typical one:

- **Timeout:** give your backend's call to LoreMind a timeout of at least **600 seconds**. Many HTTP clients and hosts default to 30 to 60 seconds and will cut a slow first reply off. Raise every hop between the game and LoreMind: your HTTP client, your function or server request timeout (for example Cloud Functions, Cloud Run, AWS Lambda or API Gateway limits), and any load balancer or reverse proxy idle timeout. If a hop cannot wait that long, that hop sets your worst case; a request it cuts off returns an error to the player, never a reply without lore.
- **SDK timeout:** keep `CustomBackendTransport`'s `timeoutSeconds` at its default (600) or longer.
- **Errors:** forward LoreMind's status code, JSON body and `Retry-After` header unchanged. The SDK maps the status to the same error codes as in the Editor (`RATE_LIMITED`, `INSUFFICIENT_CREDITS`, `TERMS_NOT_ACCEPTED` ...). On a 503 `Lore unavailable` (credits refunded), the SDK waits the `Retry-After` delay and retries, up to 3 attempts in all; then it reports `LORE_UNAVAILABLE`.
- **No fallback dialogue:** never answer the game with a canned or generic NPC line when LoreMind fails. Return the error; an NPC reply must always come from LoreMind with the NPC's lore.
- **Retries in your backend:** if your backend retries on its own, retry only a 503 that carries `Retry-After`, after that delay. Do not retry timeouts: the request may already have been processed.

### Programmatic Configuration

You can also configure the transport in code. Set **Transport Mode** to **SetInCode** in the Control Panel: the settings then create no transport, and the build check does not ask for a backend URL.

```csharp
using Peek.LoreMind.Cloud;

// Set the backend URL programmatically
var transport = new CustomBackendTransport(
    backendUrl: "https://api.yourgame.com/api/npc/interact"
);
npc.SetTransport(transport);
```

This is useful if you need different backends for different environments (dev, staging, production), or your own `ILoreMindTransport`. Call `SetTransport` before the NPC's first request: in **SetInCode** mode an NPC without a transport answers with `CONFIG_ERROR`.

### Long-Term Memory

Memory requires long-term memory to be turned on for your project (by LoreMind support; not available for projects marked **Players under 18**) and a `playerId` to identify players. Your backend provides the `playerId`:

```json
{
  "text": "Hello!",
  "entityMindId": "em_innkeeper",
  "playerId": "steam_76561198012345678",
  "memory": { "retrieve": true }
}
```

Good player ID choices:

- Platform IDs: `steam_76561198012345678`, `epic_abc123`
- Game account IDs: `account_12345`
- Persistent UUIDs: `550e8400-e29b-41d4-a716-446655440000`

Avoid:

- Temporary session IDs (memories will not persist)
- Email addresses (PII concerns)
- Device IDs (players switch devices)

### Signed Players for Your Backend

With **Require Signed Players** on (dashboard: your project's **Settings > Signed Players**), LoreMind recalls and saves a player's memories only when the request also carries `playerAssertion`: a token your backend signed for that `playerId`. Requests that don't ask for memory are not affected.

Your backend:

1. Keeps the project's player signing secret in its environment, like the Server API Key. Never put it in a game build.
2. Signs a token for each memory request: an HS256 JWT whose `sub` is the request's `playerId` (the one from the verified session, never one the game sent) and whose `exp` is at most 1 hour away (5 minutes is plenty).
3. Adds it to the body as `playerAssertion` before forwarding:

```json
{
  "text": "Do you remember me?",
  "entityMindId": "em_innkeeper",
  "playerId": "steam_76561198012345678",
  "memory": { "retrieve": true },
  "playerAssertion": "eyJhbGciOiJIUzI1NiJ9..."
}
```

If your backend gives the token to the game instead, the game passes it with `npc.PlayerAssertion` (see [Signed Players](#signed-players)) and your backend forwards it unchanged. Without a valid token, the request fails with HTTP 403 `PLAYER_ASSERTION_REQUIRED` or `PLAYER_ASSERTION_INVALID`, and nothing is charged.

Memory requests sent from the Unity Editor with your Server Key carry no token unless you set one, so while signed players are required, they are refused. Signing code for Node.js, Python and C#: https://loremind.peekgames.dev/docs/api/signed-players

### Testing Checklist

Before shipping, verify:

- [ ] API key is stored in backend environment variables (not in code)
- [ ] API key is NOT in your game build
- [ ] Player authentication works correctly (requests without a valid session token are rejected)
- [ ] `playerId` comes from the verified token, never from the request body
- [ ] Each player has a request limit
- [ ] Error responses are handled gracefully (a "try again" state, never canned NPC dialogue)
- [ ] Every timeout between the game and LoreMind is at least 600 seconds (see [Timeouts and Slow First Replies](#timeouts-and-slow-first-replies))
- [ ] LoreMind's status code, body and `Retry-After` header are forwarded unchanged
- [ ] Rate limits reviewed in Dashboard
- [ ] Long-term memory works (if using)
- [ ] If signed players are required: your backend sends `playerAssertion` with every memory request, and the signing secret is not in your game build

### Security Best Practices

#### Never Expose Your API Key

- Store it in environment variables on your backend
- Never commit it to version control
- Never include it in game builds

#### Validate Requests

- Authenticate players before forwarding requests (verify the session token)
- Take `playerId` from the verified token; ignore the one in the body
- Rate-limit per player; LoreMind's limits protect your project's credits, not against one player flooding your backend
- Consider validating `entityMindId` against an allowlist, and reject oversized bodies
- If your game runs in a browser (WebGL), allow only your game's origin in CORS

#### Use HTTPS

- LoreMind API requires HTTPS
- Your backend should require HTTPS too (release builds refuse a non-https backend URL)

#### Keep Shipped Builds Patched

- Build with a Unity version that includes the CVE-2025-59489 fix (see [Requirements](#requirements)) and rebuild games you already shipped with an older editor

#### Monitor Usage

- Set up billing alerts in the dashboard
- Review rate limits in **Dashboard > Project Settings**
- Track per-player usage if needed

---

## 8. API Reference

Complete reference for the LoreMind Unity SDK. Each API includes practical usage examples.

### LoreMindNPC

**Namespace:** `Peek.LoreMind`

Main component for NPC intelligence. Attach to any GameObject to enable AI conversations.

#### RespondAsync

Generate an NPC response to player text.

```csharp
Task<NPCResponse> RespondAsync(string playerText)
Task<NPCResponse> RespondAsync(string playerText, CancellationToken cancellationToken)
```

Never returns null and never throws for a failed request; see [What Happens on Every Request](#what-happens-on-every-request). Player text is limited to 2,000 characters by the server.

**Example: Basic conversation**

```csharp
var npc = GetComponent<LoreMindNPC>();
var response = await npc.RespondAsync("What do you know about the dragon?");

if (response.success)
{
    dialogueUI.ShowText(response.response);
}
else
{
    Debug.LogError($"Error: {response.error} - {response.message}");
}
```

#### Respond

Fire-and-forget version. Use with events instead of await.

```csharp
void Respond(string playerText)
```

**Example: Event-based dialogue**

```csharp
void Start()
{
    npc.OnResponseReceived.AddListener(text => dialogueUI.ShowText(text));
    npc.OnError.AddListener(error => Debug.LogError(error));
}

void OnPlayerSpeak(string text)
{
    npc.Respond(text);
}
```

#### SetLocation

Set the NPC's current location context.

```csharp
void SetLocation(string location, string details = null)
```

**Example: Location-aware responses**

```csharp
// Before conversation
npc.SetLocation("The Rusty Anvil Tavern", "Crowded, smell of ale");

var response = await npc.RespondAsync("Is it always this busy?");
// NPC responds knowing they're in a busy tavern
```

#### SetCustomContext / GetCustomContext / RemoveCustomContext

Manage custom key-value context pairs.

```csharp
void SetCustomContext(string key, string value)
string GetCustomContext(string key)
void RemoveCustomContext(string key)
```

**Example: Quest-aware NPC**

```csharp
// Set quest context
npc.SetCustomContext("active_quest", "Find the missing merchant");
npc.SetCustomContext("player_reputation", "trusted_ally");

var response = await npc.RespondAsync("Any news about missing people?");
// NPC knows about the quest and trusts the player

// Clear when quest completes
npc.RemoveCustomContext("active_quest");
```

#### ClearConversationHistory

Clear the current conversation. Call when player walks away.

```csharp
void ClearConversationHistory()
```

**Example: Ending a conversation**

```csharp
void OnPlayerLeaveNPC()
{
    npc.ClearConversationHistory();
    // Next conversation starts fresh
}
```

#### Key Properties

| Property | Type | Description |
|----------|------|-------------|
| `EntityMindId` | `string` | Entity Mind to use (required, set in Inspector) |
| `Context` | `RuntimeContext` | Current situational context |
| `IsProcessing` | `bool` | True while waiting for response |
| `LastResponse` | `string` | Most recent reply text (successful replies only) |
| `LastResponseData` | `NPCResponse` | Most recent response, success or failure |
| `EnableMemoryRetrieval` | `bool` | Recall what this player said before (needs `playerId`, added by your backend) |
| `ActiveKnowledgeTags` | `string[]` | Restrict the NPC's lore to these tags (see [Limiting What an NPC Knows](#limiting-what-an-npc-knows)) |
| `AutoSenseNearby` | `bool` | Auto-detect nearby ContextTags |
| `SyncGlobalContext` | `bool` | Sync with GlobalContextManager |

#### Events

| Event | Type | When |
|-------|------|------|
| `OnResponseReceived` | `UnityEvent<string>` | A reply arrived (success only) |
| `OnResponseComplete` | `UnityEvent<NPCResponse>` | A reply arrived, with the full response (success only, after the event above) |
| `OnError` | `UnityEvent<string>` | The request failed |
| `OnRequestFinished` | `UnityEvent<NPCResponse>` | Every request, exactly once, last; success or failure (not fired for `BUSY`) |

### RuntimeContext

**Namespace:** `Peek.LoreMind.Cloud.Data`

Holds situational context for NPC responses.

#### Fields

| Field | Type | Description |
|-------|------|-------------|
| `location` | `string` | Current location name |
| `locationDetails` | `string` | Location description |
| `timeOfDay` | `string` | dawn/morning/midday/afternoon/dusk/evening/night/midnight |
| `weather` | `string` | clear/rainy/stormy/foggy/snowing |
| `atmosphere` | `string` | peaceful/tense/festive/eerie/somber |
| `nearbyCharacters` | `string[]` | Visible character names |
| `nearbyObjects` | `string[]` | Notable objects |
| `situation` | `string` | shopping/combat/exploring/trading |
| `recentEvents` | `string[]` | Recent game events |
| `npcMood` | `string` | cheerful/suspicious/nervous/tired/angry |
| `npcActivity` | `string` | What NPC is doing |
| `playerAppearance` | `string` | Player description |
| `playerReputation` | `string` | How NPC views player |
| `playerVisibleItems` | `string[]` | Notable player items |
| `custom` | `string` | Freeform custom context (max 500 chars) |

#### Properties

| Property | Type | Description |
|----------|------|-------------|
| `CustomEntries` | `IReadOnlyList<RuntimeContext.ContextKeyValue>` | Read-only list of custom key-value pairs |

#### Methods

| Method | Returns | Description |
|--------|---------|-------------|
| `Clone()` | `RuntimeContext` | Create a deep copy of this context |
| `HasAnyContext()` | `bool` | True if any context field is set |
| `ClearCustomEntries()` | `void` | Remove all custom key-value pairs |

**Example: Full context setup**

```csharp
var context = npc.Context;
context.location = "Blacksmith Shop";
context.locationDetails = "Hot forge, smell of metal";
context.timeOfDay = "afternoon";
context.npcActivity = "hammering at the anvil";
context.npcMood = "focused";
context.playerAppearance = "carrying a broken sword";
context.recentEvents = new[] { "Dragon spotted near the village" };
```

#### SetCustom / GetCustom / RemoveCustom

Manage custom context key-value pairs.

```csharp
context.SetCustom("faction", "Silver Hawks");
string faction = context.GetCustom("faction");
context.RemoveCustom("faction");
```

### NPCResponse

**Namespace:** `Peek.LoreMind.Cloud.Data`

Response returned from `RespondAsync()`.

#### Fields

| Field | Type | Description |
|-------|------|-------------|
| `success` | `bool` | True if response generated |
| `response` | `string` | NPC's dialogue text |
| `character` | `string` | Character name |
| `metadata` | `ResponseMetadata` | Extra details about the response |
| `error` | `string` | Error code if failed |
| `message` | `string` | Error message if failed |
| `retryAfter` | `int` | Seconds to wait before trying again (rate limit, or lore unavailable) |

An error response never carries dialogue: `response` is empty, and the SDK never substitutes a canned or fallback line. Compare `error` against the constants in `Peek.LoreMind.Cloud.LoreMindErrorCodes` (see [Error Codes](#error-codes)).

**Example: Handling responses**

```csharp
var response = await npc.RespondAsync("Hello!");

if (response.success)
{
    dialogueUI.ShowText(response.response);
}
else
{
    Debug.LogError($"NPC error: {response.error} - {response.message}");
}
```

### ResponseMetadata

**Namespace:** `Peek.LoreMind.Cloud.Data`

Extra details included with each response.

#### Fields

| Field | Type | Description |
|-------|------|-------------|
| `memoryCheckpoint` | `bool` | True when earlier turns were moved to long-term memory; the SDK then trims its history. |
| `warnings` | `string[]` | Server notes about the request, for example `activeKnowledgeTags` the Entity Mind does not have. Null when there is nothing to report. For developers, not players. |

> **Note:** Usage statistics (credits, tokens, latency) are available in the LoreMind Dashboard. The SDK focuses on game-side concerns only.

### LocationZone

**Namespace:** `Peek.LoreMind.Context`

Trigger-based zone that auto-updates NPC location context.

#### Properties

| Property | Type | Description |
|----------|------|-------------|
| `LocationName` | `string` | Location name |
| `LocationDetails` | `string` | Location description |
| `Weather` | `string` | Weather override |
| `Atmosphere` | `string` | Atmosphere override |
| `Priority` | `int` | For overlapping zones |
| `CustomContext` | `IReadOnlyList<ContextEntry>` | Custom key-value pairs |

**Example: Zone setup via code**

```csharp
var zone = gameObject.AddComponent<LocationZone>();
// Configure via inspector fields or serialized properties
```

NPCs implement `ILocationZoneReceiver` automatically and update their context when entering/exiting zones.

### ContextTag

**Namespace:** `Peek.LoreMind.Context`

Marker for entities that NPCs can perceive.

#### Properties

| Property | Type | Description |
|----------|------|-------------|
| `DisplayName` | `string` | How NPCs see this |
| `Category` | `ContextCategory` | Character/Object/Item/Landmark |
| `Details` | `string` | Additional info when close |
| `DetailsRadius` | `float` | Distance for details (0 = always) |

**Example: Suspicious NPC tag**

```csharp
// In inspector:
// Display Name: "Hooded stranger"
// Category: Character
// Details: "Covered in dried blood, watching the door"
// Details Radius: 5.0

// When player asks NPC about surroundings:
// "There's a hooded stranger over there. Be careful - I saw blood on his cloak."
```

### GlobalContextManager

**Namespace:** `Peek.LoreMind.Context`

Singleton for shared world state.

#### Methods

| Method | Description |
|--------|-------------|
| `SetTimeOfDay(string)` | Update global time |
| `AddWorldEvent(string)` | Add event NPCs know about |
| `ClearWorldEvents()` | Remove all world events |
| `SetCustom(key, value)` | Set global custom context |
| `GetCustom(key)` | Get global custom context |
| `RemoveCustom(key)` | Remove global custom context |

**Example: Day/night cycle**

```csharp
public class DayNightManager : MonoBehaviour
{
    void OnTimeChanged(float gameHours)
    {
        var global = GlobalContextManager.Instance;

        if (gameHours < 6) global.SetTimeOfDay("night");
        else if (gameHours < 12) global.SetTimeOfDay("morning");
        else if (gameHours < 18) global.SetTimeOfDay("afternoon");
        else global.SetTimeOfDay("evening");
    }

    void OnMajorEvent(string eventDescription)
    {
        GlobalContextManager.Instance.AddWorldEvent(eventDescription);
        // All NPCs with SyncGlobalContext=true now know about this event
    }
}
```

### LoreMindVoiceInput

**Namespace:** `Peek.LoreMind.Voice`

Optional voice input component. Requires whisper.unity.

#### Methods

| Method | Description |
|--------|-------------|
| `StartCapture()` | Begin recording. Raises `OnError` instead when speech-to-text is off, microphone permission was denied, or the microphone is not running yet |
| `StopCapture()` | Stop and transcribe |
| `CaptureAndTranscribeAsync(float)` | Record for duration (0 = until push-to-talk release or max duration), return this capture's text or null |
| `CancelCapture()` | Stop and discard the audio (nothing is transcribed; a waiting `CaptureAndTranscribeAsync` returns null) |

Captures stop at the maximum recording duration with or without push-to-talk. After the component is disabled or destroyed, a transcription still in progress delivers nothing.

#### Properties

| Property | Type | Description |
|----------|------|-------------|
| `IsCapturing` | `bool` | Currently recording |
| `IsTranscribing` | `bool` | Currently processing |
| `CaptureDuration` | `float` | Current recording length |
| `LastTranscription` | `string` | Most recent text |
| `PushToTalk` | `bool` | Use push-to-talk mode |
| `PushToTalkKey` | `KeyCode` | Key to hold for recording |
| `TargetNPC` | `LoreMindNPC` | Auto-send transcriptions here |

**Example: Manual voice capture**

```csharp
async void OnVoiceButtonPressed()
{
    // Duration depends on expected speech length - adjust for your game
    string text = await voiceInput.CaptureAndTranscribeAsync(maxDuration);

    if (!string.IsNullOrEmpty(text))
    {
        npc.Respond(text);
    }
}
```

### INpcContextProvider

**Namespace:** `Peek.LoreMind.Context`

Interface for custom context providers. Implement this to inject context from your game systems.

```csharp
public interface INpcContextProvider
{
    NpcContextData GetCurrentContext();
}
```

**Example: Quest system integration**

```csharp
public class QuestContextProvider : MonoBehaviour, INpcContextProvider
{
    public NpcContextData GetCurrentContext()
    {
        return new NpcContextData
        {
            situation = QuestManager.ActiveQuest?.Type ?? "exploring",
            npcMood = HostilitySystem.IsHostile(gameObject) ? "hostile" : "neutral",
            playerReputation = FactionSystem.GetReputation("Innkeepers") > 50 ? "trusted" : "stranger",
            recentEvents = QuestManager.GetRecentEventSummaries(3)
        };
    }
}
```

Attach to the same GameObject as `LoreMindNPC`. Context is fetched automatically before each API request.

### ISpeechToTextProvider

**Namespace:** `Peek.LoreMind.Services`

Interface for speech-to-text providers. Implement this to use your own STT solution.

```csharp
public interface ISpeechToTextProvider
{
    Task<string> TranscribeAsync(float[] audioData, int sampleRate, int channels);
    Task<bool> InitializeAsync();
    void Dispose();
    bool IsReady { get; }
    string ProviderName { get; }
}
```

### Enums

#### ContextCategory

```csharp
enum ContextCategory
{
    Character,  // NPCs, creatures, enemies
    Object,     // Furniture, decorations
    Item,       // Weapons, tools, consumables
    Landmark    // Buildings, monuments
}
```

#### TransportMode

```csharp
enum TransportMode
{
    EditorDirect = 0,  // Direct API calls in Editor (testing); client builds fail
    CustomBackend = 1, // Route through the backend URL in the settings (production)
    SetInCode = 2      // Your code calls npc.SetTransport(...); the settings create no transport
}
```

### Transport System

The transport system handles how NPC requests are sent. Most developers configure this through the Control Panel, but you can use these APIs for advanced scenarios.

#### ILoreMindTransport

Interface for custom transport implementations.

```csharp
public interface ILoreMindTransport
{
    Task<NPCResponse> SendRequestAsync(NPCRespondRequest request);
    bool IsReady { get; }

    event Action<NPCRespondRequest> OnRequestSending;
    event Action<NPCResponse> OnResponseReceived;
    event Action<Exception> OnTransportError; // only when sending throws; HTTP and network failures are responses
}
```

A transport must never invent dialogue: on failure, return an `NPCResponse` with `success = false` and an error code.

**Cancellation (optional).** To support cancellation, also implement `ICancellableLoreMindTransport`, which adds `Task<NPCResponse> SendRequestAsync(NPCRespondRequest request, CancellationToken cancellationToken)`. The built-in transports do. `ILoreMindTransport` itself is unchanged, so existing custom transports keep working: when they are cancelled, `LoreMindNPC` lets the request finish and then reports `CANCELLED`.

**Example: Custom logging transport**

```csharp
public class LoggingTransport : ILoreMindTransport
{
    private readonly ILoreMindTransport _inner;

    public LoggingTransport(ILoreMindTransport inner)
    {
        _inner = inner;
    }

    public bool IsReady => _inner.IsReady;

    public event Action<NPCRespondRequest> OnRequestSending;
    public event Action<NPCResponse> OnResponseReceived;
    public event Action<Exception> OnTransportError;

    public async Task<NPCResponse> SendRequestAsync(NPCRespondRequest request)
    {
        Debug.Log($"Sending: {request.text}");
        var response = await _inner.SendRequestAsync(request);
        Debug.Log($"Received: {response.response}");
        return response;
    }
}
```

#### DirectApiTransport

Sends requests directly to LoreMind API. Used for Editor testing.

The SDK creates this automatically in the Editor from Control Panel settings.

**Available only in the Editor and in Dedicated Server builds (`UNITY_SERVER`).** Game client code that uses it does not compile, because it sends a Server API key. In client builds, use `CustomBackendTransport`. On a Dedicated Server, see [Dedicated Server Builds](#dedicated-server-builds).

The constructor throws `ArgumentException` unless the base URL is `https` (plain `http` only to `localhost` in the Editor and Development Builds). The constructor's `playerId` is a default: a request that already carries `playerId` keeps it.

`LoreService` and `EntityMind` (the 1.0 API) are obsolete: use `LoreMindNPC`. `LoreService.SetServerMediatedAuth` also works only in the Editor and Dedicated Server builds.

#### CustomBackendTransport

Routes requests through your game server. Used for production.

```csharp
var transport = new CustomBackendTransport(
    backendUrl: "https://api.yourgame.com/api/npc/interact"
);
npc.SetTransport(transport);
```

**Parameters:**

- `backendUrl`: your server endpoint that forwards to LoreMind. It receives the player's session token, so it must be `https` without a user name or password (plain `http` only to `localhost` in the Editor and Development Builds). Otherwise the transport is not ready (`IsReady` is false) and every request fails with `CONFIG_ERROR` without sending anything.
- `timeoutSeconds` — Request timeout in seconds (default: 600, `LoreMindRequestPolicy.RequestTimeoutSeconds`). Do not lower it: the first request after a period of inactivity can take minutes. Your backend's own timeout must be at least as long; see [Timeouts and Slow First Replies](#timeouts-and-slow-first-replies).

**Properties:**

- `AuthTokenProvider` (`Func<Task<string>>`) — returns the player's session token, sent as `Authorization: Bearer <token>`. `CustomBackendTransport.DefaultAuthTokenProvider` applies to every instance that has none.
- `ConfigureRequest` (`Action<UnityWebRequest>`) — adds your own headers. `CustomBackendTransport.DefaultConfigureRequest` applies to every instance that has none.

Responses larger than 1 MiB are refused (`RESPONSE_TOO_LARGE`). Redirects are not followed. `activeKnowledgeTags` with a `null`, empty or whitespace-only entry, more than 50 tags or a tag over 100 characters are refused with `VALIDATION_ERROR` before sending, and so is a `conversationHistory` message whose role is not `user` or `assistant` or that has no content.

### Timeouts and Retries

The first NPC request after a period of inactivity can take minutes. LoreMind never answers without the NPC's lore: when the lore is unavailable, it answers HTTP 503 `Lore unavailable` with a `Retry-After` header and refunds the credits.

The SDK's policy (`Peek.LoreMind.Cloud.LoreMindRequestPolicy`):

| Setting | Value | Behavior |
|---------|-------|----------|
| `RequestTimeoutSeconds` | 600 | Client timeout for NPC requests and every Editor API call. |
| `MaxAttempts` | 3 | A 503 with `Retry-After` is retried after that delay: one request plus up to two retries. |
| `MaxRetryAfterSeconds` | 25 | A longer requested wait is not slept through; the error goes to your game with `retryAfter` set. |

Nothing else is retried automatically: timeouts and dropped connections are not retried. Every failure reaches your game through `OnError` and the returned `NPCResponse`; show a "thinking" indicator while `IsProcessing` is true, and a "try again" state on `LORE_UNAVAILABLE`, never a made-up line.

### Error Codes

Every failure returns an `NPCResponse` with `success = false`, a code in `error` (constants in `Peek.LoreMind.Cloud.LoreMindErrorCodes`) and a readable `message` (the server's own explanation when it gives one). `response` is always empty: show a "try again" state, never made-up dialogue. The same codes are used with `DirectApiTransport` (Editor) and `CustomBackendTransport` (production), as long as your backend forwards LoreMind's status code and body unchanged.

| Code | Meaning | Action |
|------|---------|--------|
| `CONFIG_ERROR` | Not set up: no transport (e.g. EditorDirect in a client build, or no backend URL), no Entity Mind ID, or in the Editor no Server key / test player | Check the Control Panel |
| `EMPTY_TEXT` | `RespondAsync` was called with empty text | Send the player's text |
| `BUSY` | The NPC is still answering the previous request (no event fires) | Wait for `OnRequestFinished` |
| `CANCELLED` | Cancelled: NPC destroyed, Play mode ended, or your token | Nothing to show |
| `VALIDATION_ERROR` | Request rejected as invalid (HTTP 400), e.g. text over 2,000 characters, more than 50 knowledge tags, or an empty knowledge tag | Check `message` |
| `UNKNOWN_KNOWLEDGE_TAGS` | None of the request's `activeKnowledgeTags` exist on the Entity Mind (HTTP 400). No reply, no credits used. `message` names the tags | Fix the NPC's Active Knowledge Tags (a tag renamed or removed in the dashboard); retrying does not help |
| `AUTH_FAILED` | Key or player token rejected (HTTP 401), or your `AuthTokenProvider` returned no token | Check the key (`sk_server_`) or the player's login |
| `INSUFFICIENT_CREDITS` | Out of credits (HTTP 402) | Purchase more at https://loremind.peekgames.dev |
| `FORBIDDEN` | Key not allowed for this call (HTTP 403), e.g. an Editor key (`sk_editor_`) used for NPC requests | Use a Server key |
| `TERMS_NOT_ACCEPTED` | A team owner or admin must accept the updated Terms of Service (HTTP 403) | Sign in to the dashboard and accept them |
| `PLAYER_ASSERTION_REQUIRED` | Your project requires signed players and this memory request has no `playerAssertion` (HTTP 403). No reply, no credits used | Have your server sign the player and send the token with the request; retrying unchanged does not help |
| `PLAYER_ASSERTION_INVALID` | The `playerAssertion` was refused: malformed, expired, valid for more than 1 hour, signed with another secret, or for another player (HTTP 403). No reply, no credits used | Get a new token signed for this `playerId` with the current signing secret |
| `ENTITY_MIND_NOT_FOUND` | The Entity Mind ID does not exist in this project (HTTP 404) | Pick the NPC again in the Inspector |
| `NOT_FOUND` | Something else was not found (HTTP 404), e.g. the backend path | Check URLs |
| `RATE_LIMITED` | Too many requests (HTTP 429) | Wait `retryAfter` seconds (from the `Retry-After` header) |
| `LORE_UNAVAILABLE` | The NPC's lore was unavailable (HTTP 503), even after the SDK's retries. No credits used. | Let the player try again after `retryAfter` seconds |
| `SERVICE_UNAVAILABLE` | Generation failed (HTTP 503). No credits used. | Retry later |
| `SERVER_ERROR` | Unexpected server error (HTTP 5xx) | Retry later |
| `REQUEST_FAILED` | No usable response from LoreMind: no connection, or no reply within 600 s (`message` is `Request timeout`) | Check the connection, then retry |
| `CONNECTION_ERROR` | `CustomBackendTransport` could not reach your backend, or no reply within `timeoutSeconds` | Check the backend is up and its timeouts (see [Timeouts and Slow First Replies](#timeouts-and-slow-first-replies)) |
| `RESPONSE_TOO_LARGE` | The response was larger than 1 MiB | Check what your backend returns |
| `PARSE_ERROR` | The response was not valid `NPCResponse` JSON | Return LoreMind's body unchanged |
| `TRANSPORT_ERROR` | The transport threw an exception, or a custom transport returned nothing | Check the Console |

A custom backend may also return its own JSON error body (`{"success": false, "error": "...", "message": "..."}`). If `error` is one of the codes above it is kept as is; otherwise the SDK maps the HTTP status as in the table and keeps your `message`.

---

## 9. Example Scenes

The Examples sample shows common integration patterns. Import it from **Window > Package Manager > LoreMind > Samples**; Unity copies it to `Assets/Samples/LoreMind/<version>/Examples/`. File paths below are relative to that folder.

### SimpleNPCDemo

**File:** `Examples/Scripts/SimpleNPCDemo.cs`

A minimal text-based NPC interaction demo. Shows the basic API-first approach without voice input.

**What it demonstrates:**

- Subscribing to `OnResponseReceived` and `OnError` events
- Sending player messages via `npc.Respond()` (fire-and-forget)
- An alternative `SendMessageAsync()` method using async/await with full response data
- Disabling the Send button while the NPC is processing

**Key code pattern:**

```csharp
// Event-based approach
npc.OnResponseReceived.AddListener(HandleResponse);
npc.OnError.AddListener(HandleError);
npc.Respond(message);

// Or async approach: RespondAsync raises the same events, so update the UI
// in one place (the event handlers) and use the result only for extra data
NPCResponse response = await npc.RespondAsync(message);
if (!response.success)
{
    Debug.Log($"Failed with {response.error}");
}
```

### ChatUIManager

**File:** `Examples/Scripts/ChatUIManager.cs`

A full-featured chat interface with scrolling message history, colored player/NPC names, and optional voice input integration.

**What it demonstrates:**

- Building a scrollable chat UI with Unity UI (`Text`, `InputField`, `ScrollRect`)
- Showing player and NPC text safely: rich-text tags in a message are neutralized, so a reply cannot restyle the chat
- Using `OnRequestFinished` to leave the "waiting" state after every request, success or failure
- Working with either input backend: in a project that uses only the Input System package, the scene's `StandaloneInputModule` is replaced at runtime with `InputSystemUIInputModule`
- Managing cursor lock state for chat focus/unfocus
- Integrating `LoreMindVoiceInput` transcriptions into the chat flow
- Switching target NPCs at runtime via `SetTargetNPC()`
- Handling Enter key to send, Escape key to unfocus

### DemoGameManager

**File:** `Examples/Scripts/DemoGameManager.cs`

Shows how your game systems push **global context** that affects all NPCs.

**What it demonstrates:**

- Using `GlobalContextManager.Instance` to set shared world state
- Setting time of day from a day/night cycle system
- Adding world events that all NPCs become aware of

**Key code pattern:**

```csharp
var global = GlobalContextManager.Instance;
global.SetTimeOfDay("late evening");
global.AddWorldEvent("Security breach detected in Sector 7 two hours ago");
```

### DemoContextProvider

**File:** `Examples/Scripts/DemoContextProvider.cs`

Shows how to implement `INpcContextProvider` for **per-NPC context** sourced from your game systems.

**What it demonstrates:**

- Implementing the `INpcContextProvider` interface
- Returning `NpcContextData` with situation, mood, activity, player appearance, reputation, visible items, and recent events
- How context is gathered on-demand (just before each API request)
- Using Inspector fields to simulate what your quest/AI/inventory systems would provide

**Key code pattern:**

```csharp
public class DemoContextProvider : MonoBehaviour, INpcContextProvider
{
    public NpcContextData GetCurrentContext()
    {
        return new NpcContextData
        {
            situation = _situation,
            npcMood = _npcMood,
            npcActivity = _npcActivity,
            playerAppearance = _playerAppearance,
            playerReputation = _playerReputation,
            playerVisibleItems = _playerVisibleItems,
            recentEvents = _recentEvents
        };
    }
}
```

### Running the Example Scene

1. Import the Examples sample (see above), then open `Scenes/LoreMindExample.unity` in the imported folder
2. Ensure your API keys are configured in the Control Panel (see Section 2)
3. Press **Play**
4. Type messages in the chat input field and press Enter
5. The NPC will respond based on its Entity Mind personality and the context provided by `DemoGameManager` and `DemoContextProvider`

---

## 10. Troubleshooting

### Installation Issues

#### Welcome window does not appear

Open it manually: **Window > LoreMind > Welcome**

#### Control Panel will not open

Try reimporting the SDK package or restarting Unity.

### API Key Issues

#### "Invalid API key"

- Editor keys start with `sk_editor_`
- Server keys start with `sk_server_`
- Make sure you copied the full key

#### "Unauthorized" errors

- Check your API key is correct
- Verify the key is in the `Authorization` header (backend setup)
- Make sure you are using the correct key type (Editor Key for editor tools, Server Key for NPC interactions)

### Entity Mind Issues

#### Entity Mind dropdown is empty

1. Check your Editor API Key is set (starts with `sk_editor_`)
2. Verify internet connection
3. Click the **Refresh** button next to the dropdown
4. Ensure you have created at least one Entity Mind in the dashboard

#### "Entity Mind not found" (`ENTITY_MIND_NOT_FOUND`)

- Verify the `entityMindId` exists in your dashboard
- Check for typos in the ID

#### `TERMS_NOT_ACCEPTED`

LoreMind updated its Terms of Service. A team owner or admin must sign in to the dashboard and accept them; the key works again right after.

#### `PLAYER_ASSERTION_REQUIRED` / `PLAYER_ASSERTION_INVALID`

Your project requires signed players, and a memory request came without a valid `playerAssertion`. LoreMind did not reply and used no credits. Check that your backend signs a new token for each memory request, for the same `playerId` it sends, with the current signing secret, and that its clock is correct. In the Editor, memory requests carry no token unless you set `PlayerAssertion`: test memory in the dashboard Playground, or turn signed players on once your backend signs players. See [Signed Players for Your Backend](#signed-players-for-your-backend).

#### `FORBIDDEN` with an `sk_editor_` key

Editor keys cannot make NPC requests. Use a Server key (`sk_server_`) for the Editor Testing field and on your backend.

### NPC Response Issues

#### NPC not responding

- Check the Console for error messages
- Verify internet connection
- Ensure the Entity Mind is selected in the Inspector

#### "Insufficient credits"

- Purchase more credits at https://loremind.peekgames.dev
- Check your balance in **Dashboard > Billing**

#### First reply after a quiet spell is slow

The first request after a period of inactivity can take minutes. Later replies are fast. Show a "thinking" indicator while `npc.IsProcessing` is true. See [Timeouts and Retries](#timeouts-and-retries).

#### `LORE_UNAVAILABLE` / "The NPC's lore could not be searched right now"

The NPC's lore was unavailable, so LoreMind did not reply (it never replies without lore) and used no credits. The SDK already waited and retried as the server asked. Let the player try again after `response.retryAfter` seconds.

#### `UNKNOWN_KNOWLEDGE_TAGS` / "None of the requested activeKnowledgeTags exist on this Entity Mind"

The NPC's Active Knowledge Tags (Inspector or `ActiveKnowledgeTags`) do not match any tag of its Entity Mind, so it would have no lore to answer from. LoreMind did not reply and used no credits. Compare the tags with the Entity Mind's tags in the dashboard (a renamed or removed tag is the usual cause), or clear the list to use all of the mind's tags. When only some tags are unknown, the NPC answers and each unknown tag is shown as a Console warning.

#### "Request timeout"

No reply arrived within the client timeout. Keep the SDK's timeout at 600 seconds (the default) and, with a custom backend, raise every timeout on the way to LoreMind (see [Timeouts and Slow First Replies](#timeouts-and-slow-first-replies)).

### Voice Input Issues

#### No microphone detected

Check microphone permissions:

- **Windows**: Settings > Privacy > Microphone
- **macOS**: System Preferences > Security & Privacy > Microphone
- **Android / iOS**: the SDK asks for permission when voice input starts. If the player denied it, `OnMicrophonePermissionDenied` fires; recording starts once they allow it in the system settings and return to the game (or call `RetryMicrophone()`). On iOS, set **Microphone Usage Description** in Player Settings.

#### "Microphone capture is not compiled into this project"

Install whisper.unity (Section 6), or add the `LOREMIND_MICROPHONE` scripting define if you use your own speech-to-text. This is an error only when Speech-to-Text is enabled in the Control Panel. In a text-only project (Speech-to-Text off), a `MicrophoneInputHandler` in the scene, such as the example scene's voice objects, switches itself off with a single warning (shown at the Warnings log level).

#### Whisper model download "rejected and deleted"

The downloaded file did not match the expected size and SHA-256, so it was not installed. Try again; if it keeps failing, download the file manually from the pinned link shown in the Control Panel.

#### Transcription returns empty

- Verify recording was not too short (below MinRecordingSeconds); those captures are ignored without an error, as accidental taps
- "No speech was recognized" means Whisper ran and heard nothing usable: speak louder or closer to the microphone
- "Transcription failed" means Whisper could not run: no WhisperManager in the loaded scenes, or its model file is missing or broken (check the WhisperManager's model path and the Console)

#### "Speech-to-text not enabled"

Open **Window > LoreMind > Control Panel > Voice** and enable **Speech-to-Text**.

#### First transcription is slow

Whisper runs locally and must load its model first. The WhisperManager loads it on Awake when its **Init On Awake** option is on; otherwise LoreMind starts loading it when voice input starts. A transcription requested while the model is still loading waits for it. Later transcriptions are faster.

### Backend / Production Issues

#### "Unauthorized" errors from LoreMind

- Check your API key is correct (starts with `sk_server_`)
- Verify the key is in the `Authorization` header
- Make sure you are using a Server Key, not an Editor Key

#### Requests not reaching your backend

- Check the backend URL is correct in Control Panel
- Verify your backend is running and accessible
- Check for CORS issues if testing in browser

#### Memory not working

- Check that long-term memory is on for your project: your project's page in the LoreMind dashboard shows its status. LoreMind support turns it on and records the memory agreement; it is not available for projects marked **Players under 18**. While it is off, NPCs still answer, but no memories are stored or recalled.
- Ensure your backend adds `playerId` (from the verified player token) to requests
- Use consistent player IDs across sessions
- Verify `memory: { retrieve: true }` is included (`EnableMemoryRetrieval` on the NPC)

#### `AUTH_FAILED` before anything reaches your backend

Your `AuthTokenProvider` returned no token or threw, so the SDK did not send the request. Make sure the player is logged in before talking to NPCs.

---

## 11. Support & Links

### Resources

- **Dashboard & Account**: https://loremind.peekgames.dev
- **Online Documentation**: https://loremind.peekgames.dev/docs/unity-sdk
- **Releases and release notes**: https://github.com/peekllc/loremind-unity-sdk/releases

### Getting Help

- **Email**: support@peekgames.dev

### Quick Links

| Task | Where |
|------|-------|
| Create an account | https://loremind.peekgames.dev |
| Create Entity Minds | Dashboard > Entity Minds > Create |
| Get API keys | Dashboard > Projects > API Keys |
| Check credits | Dashboard > Billing |
| Configure SDK | Unity: Window > LoreMind > Control Panel |

---

*LoreMind Unity SDK is developed by PEEK. All trademarks are the property of their respective owners.*
