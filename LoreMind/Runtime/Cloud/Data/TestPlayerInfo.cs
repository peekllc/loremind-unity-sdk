using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a test player from the cloud.
    /// Test players are used for Editor testing of Server Mediated mode.
    /// </summary>
    [Serializable]
    public class TestPlayerInfo
    {
        /// <summary>Database ID of the test player.</summary>
        public string id;

        /// <summary>Display name for the test player.</summary>
        public string name;

        /// <summary>Player ID used in API calls (e.g., "test_player_1").</summary>
        public string playerId;

        /// <summary>Number of memories stored for this player.</summary>
        public int memoryCount;

        /// <summary>ISO timestamp when the test player was created.</summary>
        public string createdAt;

        /// <summary>ISO timestamp when the test player was last updated.</summary>
        public string updatedAt;
    }

    /// <summary>
    /// Response wrapper for fetching test players list.
    /// </summary>
    [Serializable]
    public class TestPlayersResponse
    {
        public bool success;
        public TestPlayerInfo[] testPlayers;
        public string error;
        public string message;
    }

    /// <summary>
    /// Response for single test player operations.
    /// </summary>
    [Serializable]
    public class TestPlayerResponse
    {
        public bool success;
        public TestPlayerInfo testPlayer;
        public string error;
        public string message;
    }
}
