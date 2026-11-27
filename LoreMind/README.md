# LoreMind Unity SDK

AI-powered NPCs for your Unity games. Give your characters intelligent, contextual dialogue powered by the LoreMind platform.

**Requires Unity 2022.3.62f2+, 6000.0.58f2+, 6000.2.6f2+, or 6000.3 or later** (versions with the CVE-2025-59489 fix, see the [Unity security advisory](https://unity.com/security/sept-2025-01)), and [Git](https://git-scm.com/downloads). Rebuild games you shipped with an older editor.

## Install

LoreMind installs and updates through Package Manager, from a Git URL. [Git](https://git-scm.com/downloads) must be installed on your computer.

1. Open **Window > Package Management > Package Manager** (Unity 6000.0 and 2022.3: **Window > Package Manager**).
2. Click **+** and choose **Install package from git URL** (Unity 2022.3: **Add package from git URL**).
3. Enter this URL and click **Install** (2022.3: **Add**):

   `https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind`

Or add this to the `dependencies` in `Packages/manifest.json`:

```json
"dev.peekgames.loremind": "https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind"
```

**Updates:** when a new version is out, **Window > LoreMind > Control Panel** shows **Update available**. To update, select **LoreMind** in Package Manager and click **Update** (if you don't see an **Update** button, open the **Manage** menu). Release notes: [github.com/peekllc/loremind-unity-sdk/releases](https://github.com/peekllc/loremind-unity-sdk/releases)

**Have LoreMind 1.0.8 or earlier in `Assets/LoreMind`?** Import `LoreMind-Upgrade-to-Package-Manager.unitypackage` from the [latest release](https://github.com/peekllc/loremind-unity-sdk/releases/latest) and click **Move to Package Manager**. Your settings, API keys, scenes and prefabs are kept.

## Quick Start

### 1. Get Your API Keys

1. LoreMind is invite-only right now: request access at [loremind.peekgames.dev/request-access](https://loremind.peekgames.dev/request-access), and once you're invited, sign in at [loremind.peekgames.dev](https://loremind.peekgames.dev)
2. Create a new project
3. Define your Entity Minds (NPC personalities, knowledge, backstories)
4. Copy your Editor API Key and Server API Key

### 2. Configure in Unity

1. Open **Window > LoreMind > Control Panel**
2. Enter your Editor API Key and Server API Key in the **Project** tab
3. Click **Validate** to verify connection
4. Click **Refresh Entity Minds** to sync your NPCs

### 3. Add NPCs to Your Scene

**Option A: From Menu**
- **GameObject > LoreMind > NPC** - Creates a basic LoreMindNPC
- **Tools > LoreMind > Add NPC to Scene** - Same as above

**Option B: Manual**
1. Add `LoreMindNPC` component to any GameObject
2. Select an Entity Mind from the dropdown in the Inspector

### 4. Interact with Your NPC

Use **either** the event style:

```csharp
using UnityEngine;
using Peek.LoreMind;

public class DialogueManager : MonoBehaviour
{
    public LoreMindNPC npc;

    void Start()
    {
        npc.OnResponseReceived.AddListener(text => Debug.Log($"NPC says: {text}"));
        npc.OnError.AddListener(error => Debug.LogWarning($"NPC error: {error}"));
    }

    public void TalkToNPC(string playerText)
    {
        npc.Respond(playerText); // fire-and-forget; the events report the outcome
    }
}
```

**or** await the full response (it also raises the events):

```csharp
using UnityEngine;
using Peek.LoreMind;

public class AsyncDialogueManager : MonoBehaviour
{
    public LoreMindNPC npc;

    public async void TalkToNPC(string playerText)
    {
        var response = await npc.RespondAsync(playerText); // never null
        if (response.success)
            Debug.Log($"NPC says: {response.response}");
        else
            Debug.LogWarning($"NPC error {response.error}: {response.message}");
    }
}
```

Do not call both for the same line: a second request while the first is running returns `BUSY`.

## Features

### LoreMindNPC Component

The primary component for NPC dialogue:

- **Entity Mind**: Select which AI personality to use
- **Context Fields**: Set location, mood, additional context
- **Events**: OnResponseReceived and OnResponseComplete (reply), OnError (failure), then OnRequestFinished once for every request

### Context Awareness

NPCs respond more naturally when they know about the world:

```csharp
// Set context directly on an NPC
npc.Context.location = "Blacksmith Shop";
npc.Context.timeOfDay = "evening";
npc.Context.npcMood = "tired";

// OR: Push global state once, all synced NPCs receive it at conversation time
GlobalContextManager.Instance.SetTimeOfDay("evening");
GlobalContextManager.Instance.AddWorldEvent("A dragon was sighted nearby");
```

Enable **Sync Global Context** on your NPCs to auto-receive global state. See `Examples/Scripts/DemoGameManager.cs` for a complete integration example.

### Voice Input (Optional)

For games where players speak into a microphone:

1. Install [whisper.unity](https://github.com/Macoron/whisper.unity) via **Package Manager > + > Add package from git URL** (use this exact URL, whisper.unity 1.4.0):
   `https://github.com/Macoron/whisper.unity.git?path=/Packages/com.whisper.unity#529a628a915a97799e89e061af9cb7c71407124d`
2. Enable STT in **Control Panel > Voice** tab
3. Use **GameObject > LoreMind > Player Voice Input** to add voice input to your player
4. Set the `TargetNPC` reference on the voice input component to the NPC the player should talk to

> The `LOREMIND_WHISPER` define is set automatically by the SDK's assembly definitions (a Version Define) when whisper.unity is installed. Microphone code is compiled only then (or with the opt-in `LOREMIND_MICROPHONE` define), so text-only games request no microphone permission. On Android and iOS the permission is requested when voice input starts.

## API Reference

### LoreMindNPC

```csharp
// Properties
string EntityMindId { get; set; }
bool IsProcessing { get; }
string LastResponse { get; }
NPCResponse LastResponseData { get; }

// Methods
void Respond(string playerText);
Task<NPCResponse> RespondAsync(string playerText);
Task<NPCResponse> RespondAsync(string playerText, CancellationToken cancellationToken);

// Events
UnityEvent<string> OnResponseReceived;
UnityEvent<NPCResponse> OnResponseComplete;
UnityEvent<string> OnError;
UnityEvent<NPCResponse> OnRequestFinished;
```

### LoreMindVoiceInput (Optional)

```csharp
// Properties
bool IsCapturing { get; }
bool IsTranscribing { get; }
float CaptureDuration { get; }
string LastTranscription { get; }

// Methods
void StartCapture();
void StopCapture();
Task<string> CaptureAndTranscribeAsync(float durationSeconds = 0f);

// Events
UnityEvent OnCaptureStarted;
UnityEvent OnCaptureStopped;
UnityEvent<string> OnTranscription;
UnityEvent<string> OnError;
```

## Example Scenes

Import the **Examples** sample from **Window > Package Manager > LoreMind > Samples**. Unity copies it to `Assets/Samples/LoreMind/`. It needs Unity's UI package (`com.unity.ugui`).

- **LoreMindExample** - Basic text-based NPC interaction

## Folder Structure

```
Packages/LoreMind (dev.peekgames.loremind)
├── Runtime/
│   ├── Cloud/         # Transports, API types and error codes
│   ├── Context/       # Runtime context, zones, tags
│   ├── Core/          # Logging and utilities
│   ├── Data/          # Voice capture results
│   ├── Settings/      # Project configuration
│   ├── Threading/     # Main-thread dispatcher
│   ├── Voice/         # Optional voice input
│   ├── LoreMindNPC.cs
│   └── Peek.LoreMind.Runtime.asmdef
├── Editor/            # Custom inspectors and windows
├── Samples~/Examples/ # Imported from Package Manager > Samples
├── Documentation~/    # Documentation.md and Documentation.pdf
├── CHANGELOG.md
└── README.md
```

`Assets/LoreMind/Settings/LoreMindProjectSettings.asset` is created with factory defaults the first time you open the Control Panel.

## Keep Keys Out of Version Control

Your API keys are stored in Unity's `UserSettings/` folder, and "Sync Lore" writes a local copy of your lore to `.loremind/` at the project root. Add both to your `.gitignore`:

```
/UserSettings/
/.loremind/
```

## Troubleshooting

### "API Key not configured"
Open Control Panel and enter your API keys from loremind.peekgames.dev

### "Entity Mind not found"
Click "Refresh Entity Minds" in the Control Panel to sync with the cloud

### First reply after a quiet spell is slow
The first request after a period of inactivity can take minutes. The SDK waits up to 600 seconds. Using `CustomBackendTransport`? Every timeout between your game and LoreMind (your HTTP client, function or server, load balancer) must also be at least 600 seconds. See "Timeouts and Slow First Replies" in Documentation.md.

### `LORE_UNAVAILABLE`
The NPC's lore was unavailable, so LoreMind did not reply (it never replies without lore) and used no credits. The SDK has already retried as the server asked (`Retry-After`). Let the player try again; never show a made-up line.

### `PLAYER_ASSERTION_REQUIRED` / `PLAYER_ASSERTION_INVALID`
Your project requires signed players, and a memory request had no valid `playerAssertion`. No reply, no credits used. Your backend signs a token for the same `playerId` and sends it as `playerAssertion` (or gives it to the game for `npc.PlayerAssertion`). A token is valid for at most 1 hour. `npc.PlayerAssertion` keeps the same token until you change it, so replace it with a fresh one from your server before it expires (for example, for each conversation, or after `PLAYER_ASSERTION_INVALID`). Never put the signing secret in a game build. See [Signed Players](https://loremind.peekgames.dev/docs/api/signed-players).

### Voice input not working
1. Install whisper.unity via Package Manager (see Voice Input section above)
2. Check that STT is enabled in Control Panel > Voice
3. `LOREMIND_WHISPER` is not a Player Settings define: it is set by the SDK's assembly definitions while whisper.unity is installed. If the Console says Whisper is missing, check the package in Package Manager
4. On Android and iOS, check that the player allowed the microphone

## Support

- Documentation: [loremind.peekgames.dev/docs/unity-sdk](https://loremind.peekgames.dev/docs/unity-sdk)
- Dashboard: [loremind.peekgames.dev](https://loremind.peekgames.dev)
- Support: [support@peekgames.dev](mailto:support@peekgames.dev)

## Updating from 1.0.8

What you need to do:

1. **Move to Package Manager.** Import `LoreMind-Upgrade-to-Package-Manager.unitypackage` from the [latest release](https://github.com/peekllc/loremind-unity-sdk/releases/latest) and click **Move to Package Manager** (see Install above).
2. **Send game builds through your backend.** If the transport mode is EditorDirect, switch to CustomBackend or SetInCode in Window > LoreMind > Control Panel > Project before you build. Code that creates a `DirectApiTransport` or calls `LoreService.SetServerMediatedAuth` belongs inside `#if UNITY_EDITOR || UNITY_SERVER`.
3. **Check your NPCs' Active Knowledge Tags.** Tags saved on an NPC limit it to the lore with those tags. Remove blank tags.
4. **Use https backend URLs.** Plain http works only for localhost, in the Editor and Development Builds.
5. **Enter your API key in each project.** Keys are saved per project.
6. **Using Dissonance for voice input?** Connect it with a custom audio provider.

Everything else updates automatically. After updating, LoreMind runs a one-time upgrade check that fixes what it safely can and lists what to look at. Run it again from Control Panel > Settings > Run Upgrade Check.

## Version

1.0.11 (see CHANGELOG.md and the [release notes](https://github.com/peekllc/loremind-unity-sdk/releases))

© 2025 PEEK
