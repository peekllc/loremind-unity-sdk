using System.Text;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Builds the JSON body for POST /npc/interact. Every built-in transport uses
    /// this one serializer, so they all send exactly the same fields.
    ///
    /// The field names match the server's strict request schema (unknown fields
    /// are rejected with HTTP 400): text, entityMindId, playerId, memory.retrieve,
    /// context.*, conversationHistory[].role/content, activeKnowledgeTags and playerAssertion.
    /// Strings are escaped by <see cref="LoreMindJson"/>.
    /// </summary>
    internal static class NpcRequestSerializer
    {
        /// <summary>Longest conversation message the server accepts, in characters.</summary>
        internal const int MaxMessageContentLength = 10000;

        /// <summary>Most knowledge tags one request may carry (server schema: max 50).</summary>
        internal const int MaxActiveKnowledgeTags = 50;

        /// <summary>Longest knowledge tag the server accepts (server schema: max 100 chars).</summary>
        internal const int MaxKnowledgeTagLength = 100;

        /// <summary>Longest player assertion the server accepts, in characters.</summary>
        internal const int MaxPlayerAssertionLength = 4096;

        /// <summary>The conversation history roles the server accepts.</summary>
        internal const string RoleUser = "user";
        internal const string RoleAssistant = "assistant";

        /// <summary>Length above which the folded custom context string triggers a warning.</summary>
        internal const int CustomContextWarningLength = 500;

        /// <summary>
        /// Serializes <paramref name="request"/> to the /npc/interact JSON body.
        /// Optional fields that are null or empty are omitted. Throws
        /// <see cref="System.ArgumentException"/> for a null knowledge tag or a history
        /// message the server would refuse (see <see cref="ValidateRequest"/>).
        /// </summary>
        public static string Serialize(NPCRespondRequest request)
        {
            var sb = new StringBuilder(256);
            sb.Append('{');

            // text (required)
            sb.Append("\"text\":");
            LoreMindJson.AppendString(sb, request?.text);

            if (request == null)
            {
                sb.Append('}');
                return sb.ToString();
            }

            AppendOptionalString(sb, "entityMindId", request.entityMindId);
            AppendOptionalString(sb, "playerId", request.playerId);

            if (request.memory != null)
            {
                sb.Append(",\"memory\":{\"retrieve\":");
                sb.Append(request.memory.retrieve ? "true" : "false");
                sb.Append('}');
            }

            if (request.context != null)
            {
                sb.Append(",\"context\":");
                AppendContext(sb, request.context);
            }

            if (request.conversationHistory != null && request.conversationHistory.Length > 0)
            {
                // Never send "role":null (or another role): the server refuses the
                // whole request with HTTP 400. The transports report this as
                // VALIDATION_ERROR before calling here.
                string historyError = ValidateConversationHistory(request.conversationHistory);
                if (historyError != null)
                    throw new System.ArgumentException(historyError, nameof(request));

                sb.Append(",\"conversationHistory\":[");
                bool first = true;
                foreach (var message in request.conversationHistory)
                {
                    if (message == null)
                        continue;
                    if (!first) sb.Append(',');
                    first = false;

                    string content = message.content;
                    if (content != null && content.Length > MaxMessageContentLength)
                        content = content.Substring(0, MaxMessageContentLength);

                    sb.Append("{\"role\":");
                    LoreMindJson.AppendString(sb, message.role);
                    sb.Append(",\"content\":");
                    LoreMindJson.AppendString(sb, content);
                    sb.Append('}');
                }
                sb.Append(']');
            }

            if (request.activeKnowledgeTags != null && request.activeKnowledgeTags.Length > 0)
            {
                // Never drop a null tag: { null } would be sent as [], and the server
                // treats an empty list as "no filter", widening what the NPC knows.
                if (System.Array.IndexOf(request.activeKnowledgeTags, null) >= 0)
                    throw new System.ArgumentException(
                        "Active knowledge tags cannot contain null entries.", nameof(request));
                sb.Append(",\"activeKnowledgeTags\":");
                AppendStringArray(sb, request.activeKnowledgeTags);
            }

            AppendOptionalString(sb, "playerAssertion", request.playerAssertion);

            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>
        /// Checks <paramref name="tags"/> against the server's limits (at most
        /// <see cref="MaxActiveKnowledgeTags"/> tags of at most <see cref="MaxKnowledgeTagLength"/>
        /// characters), and refuses null, empty and whitespace-only tags (they can never
        /// match a knowledge tag; a blank element left in the inspector's list is the usual
        /// cause). Returns null when valid, otherwise a message describing the problem.
        ///
        /// Tags are never dropped or truncated to make a request fit: knowledge tags
        /// can only narrow what an NPC knows, and silently removing one could widen it.
        /// </summary>
        public static string ValidateActiveKnowledgeTags(string[] tags)
        {
            if (tags == null || tags.Length == 0)
                return null;

            if (tags.Length > MaxActiveKnowledgeTags)
                return $"Too many active knowledge tags ({tags.Length}); the maximum is {MaxActiveKnowledgeTags}.";

            foreach (var tag in tags)
            {
                if (tag == null)
                    return "Active knowledge tags cannot contain null entries.";
                if (string.IsNullOrWhiteSpace(tag))
                    return "Active knowledge tags cannot be empty or whitespace. Remove the blank entry.";
                if (tag.Length > MaxKnowledgeTagLength)
                    return $"Active knowledge tag '{tag.Substring(0, 20)}...' is {tag.Length} characters; the maximum is {MaxKnowledgeTagLength}.";
            }

            return null;
        }

        /// <summary>
        /// Checks the parts of <paramref name="request"/> the server would refuse with
        /// HTTP 400 that the SDK can check before sending: the active knowledge tags
        /// (<see cref="ValidateActiveKnowledgeTags"/>), the conversation history
        /// (<see cref="ValidateConversationHistory"/>) and the player assertion's length
        /// (<see cref="ValidatePlayerAssertion"/>). Returns null when valid,
        /// otherwise a message describing the problem.
        /// </summary>
        public static string ValidateRequest(NPCRespondRequest request)
        {
            if (request == null)
                return null;
            return ValidateActiveKnowledgeTags(request.activeKnowledgeTags)
                   ?? ValidateConversationHistory(request.conversationHistory)
                   ?? ValidatePlayerAssertion(request.playerAssertion);
        }

        /// <summary>
        /// Checks the player assertion's length (at most <see cref="MaxPlayerAssertionLength"/>
        /// characters). Null or empty is valid: it is not sent. Returns null when valid,
        /// otherwise a message describing the problem. The message never contains the token.
        /// </summary>
        public static string ValidatePlayerAssertion(string playerAssertion)
        {
            if (playerAssertion != null && playerAssertion.Length > MaxPlayerAssertionLength)
                return $"The player assertion is {playerAssertion.Length} characters; the maximum is {MaxPlayerAssertionLength}.";
            return null;
        }

        /// <summary>
        /// Checks each conversation history message the way the server does: role
        /// "user" or "assistant" (exactly) and string content. The server refuses any
        /// other message with HTTP 400. A message with no role is refused here rather
        /// than given a guessed role. Null messages are skipped by the serializer and
        /// are not checked. Returns null when valid, otherwise a message describing the problem.
        /// </summary>
        public static string ValidateConversationHistory(ConversationMessage[] history)
        {
            if (history == null)
                return null;

            for (int i = 0; i < history.Length; i++)
            {
                var message = history[i];
                if (message == null)
                    continue;
                if (message.role != RoleUser && message.role != RoleAssistant)
                    return $"Conversation history message {i} has role '{message.role ?? "null"}'; the role must be " +
                           "\"user\" or \"assistant\". Create messages with ConversationMessage.User() or ConversationMessage.Assistant().";
                if (message.content == null)
                    return $"Conversation history message {i} has no content.";
            }

            return null;
        }

        private static void AppendContext(StringBuilder sb, RuntimeContext context)
        {
            sb.Append('{');
            bool first = true;

            void Field(string name, string value)
            {
                if (string.IsNullOrEmpty(value)) return;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(name).Append("\":");
                LoreMindJson.AppendString(sb, value);
            }

            void Array(string name, string[] values)
            {
                if (values == null || values.Length == 0) return;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(name).Append("\":");
                AppendStringArray(sb, values);
            }

            Field("location", context.location);
            Field("locationDetails", context.locationDetails);
            Field("timeOfDay", context.timeOfDay);
            Field("weather", context.weather);
            Field("atmosphere", context.atmosphere);
            Array("nearbyCharacters", context.nearbyCharacters);
            Array("nearbyObjects", context.nearbyObjects);
            Field("situation", context.situation);
            Array("recentEvents", context.recentEvents);
            Field("npcMood", context.npcMood);
            Field("npcActivity", context.npcActivity);
            Field("playerAppearance", context.playerAppearance);
            Field("playerReputation", context.playerReputation);
            Array("playerVisibleItems", context.playerVisibleItems);
            Field("custom", FoldCustomContext(context));

            sb.Append('}');
        }

        /// <summary>
        /// The server has a single "custom" string, so key-value custom entries are
        /// folded into it as "key: value" pairs separated by " | ".
        /// </summary>
        internal static string FoldCustomContext(RuntimeContext context)
        {
            string customValue = context.custom ?? "";
            var customEntries = context.CustomEntries;
            if (customEntries == null || customEntries.Count == 0)
                return customValue;

            var entrySb = new StringBuilder(customValue);
            foreach (var entry in customEntries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
                if (entrySb.Length > 0) entrySb.Append(" | ");
                entrySb.Append(entry.key).Append(": ").Append(entry.value ?? "");
            }
            customValue = entrySb.ToString();

            if (customValue.Length > CustomContextWarningLength)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[LoreMind] Custom context is {customValue.Length} chars (max {CustomContextWarningLength}). " +
                    "It may be truncated by the server.");
            }

            return customValue;
        }

        private static void AppendOptionalString(StringBuilder sb, string name, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            sb.Append(",\"").Append(name).Append("\":");
            LoreMindJson.AppendString(sb, value);
        }

        private static void AppendStringArray(StringBuilder sb, string[] values)
        {
            sb.Append('[');
            bool first = true;
            foreach (var value in values)
            {
                if (value == null) continue;
                if (!first) sb.Append(',');
                first = false;
                LoreMindJson.AppendString(sb, value);
            }
            sb.Append(']');
        }
    }
}
