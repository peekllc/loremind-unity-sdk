# Changelog

All notable changes to the LoreMind Unity SDK. Full release notes: https://github.com/peekllc/loremind-unity-sdk/releases

## [1.0.11] - 2026-11-26

### Added
- Signed players: `NPCRespondRequest.playerAssertion` and `LoreMindNPC.PlayerAssertion` send a token your game's server signed for the player. When your project requires signed players, long-term memory requests need it. Keep the signing secret on your server, never in a game build. See https://loremind.peekgames.dev/docs/api/signed-players
- New error codes `PLAYER_ASSERTION_REQUIRED` and `PLAYER_ASSERTION_INVALID` (HTTP 403, nothing charged), also for custom backends that forward LoreMind's answer.

### Changed
- Documentation links now point to the LoreMind site: https://loremind.peekgames.dev/docs. The **Support** buttons open an email to support@peekgames.dev.

## [1.0.10] - 2026-11-22

### Changed
- LoreMind installs from a Git URL: in Package Manager, choose **+ > Install package from git URL** and enter `https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind`. Git must be installed on your computer.
- To update, select **LoreMind** in Package Manager and click **Update** (or **Manage > Update**). When a new version is out, the Control Panel shows **Update available** with a link to the release notes, and **Settings > Updates** says how to update this project.
- The upgrade package for LoreMind 1.0.8 and earlier installs LoreMind from its Git URL. It checks that Git is installed before it changes anything.

## [1.0.9] - 2026-11-21

### Added
- LoreMind is now a Package Manager package. New versions appear in **Window > Package Manager** with an **Update** button, and **Control Panel > Settings > Updates** checks for them.
- `OnRequestFinished` event: fires once when a request ends, success or failure.
- Cancellation: `RespondAsync(text, cancellationToken)`. Requests stop when the NPC is destroyed or Play mode ends.
- `SetInCode` transport mode, for games that create their transport in code.
- `CustomBackendTransport.AuthTokenProvider` and `ConfigureRequest` for player session tokens.
- New error codes, including `FORBIDDEN`, `TERMS_NOT_ACCEPTED`, `ENTITY_MIND_NOT_FOUND`, `SERVER_ERROR`, `UNKNOWN_KNOWLEDGE_TAGS`, `BUSY`, `EMPTY_TEXT` and `CANCELLED`.
- A one-time upgrade check after updating (run it again from **Control Panel > Settings**).

### Changed
- NPC and Editor requests wait up to 600 seconds. If the NPC's lore is unavailable, the SDK retries, then reports `LORE_UNAVAILABLE`.
- Active Knowledge Tags limit an NPC to the lore with those tags. Unknown tags are ignored with a warning.
- API keys are saved per project.
- Voice input asks for microphone permission when it starts on Android and iOS, and text-only games need no microphone permission.
- The examples are a Package Manager sample: import them from **Package Manager > LoreMind > Samples**.

### Fixed
- Voice input stays responsive when nothing is recognized and works while the game is paused.
- NPC context is rebuilt for every request.
- An exception in one of your event listeners is logged and does not stop the other events.
