using System;

namespace Untangle.Core
{
    // JSON model for one level. Coordinates are slot centres in board units
    // (342 x 412, origin top-left, y down) - the same numbers you read in Figma.
    [Serializable]
    public class LevelData
    {
        public int schemaVersion = 1;
        public int id;
        public string name = "";
        public bool tutorial;          // no move limit (levels 1-5 are unlimited too unless "moves" is set)
        public string tier = "normal"; // normal | difficult | paywall - sets the spare moves (+3 / +2 / +1)
        public string intro = "";      // mechanic popup to show: sleepingMochi | switch | sleepy | twins | thin
        public int moves;              // 0 = automatic (optimal + tier buffer); > 0 = set by hand
        public SlotData[] slots = new SlotData[0];
        public YarnData[] yarns = new YarnData[0];
        public string[] wires = new string[0];   // "A-B"
        public ObstacleData[] obstacles = new ObstacleData[0];
        public MoveData[] solution = new MoveData[0];
        public MetaData meta = new MetaData();
    }

    [Serializable]
    public class SlotData
    {
        public string id;
        public float x, y;
        public string type = "normal";           // normal | switch | thin
        public string[] unlocks = new string[0]; // switch only: yarn ids
    }

    [Serializable]
    public class YarnData
    {
        public string id;
        public string slot;
        public string color = "Pink";  // Pink | Mint | Lavender | Butter
        public string @lock = "none";  // none | permanent | switch
        public int sleepy;             // 0 = normal, N = moves before it falls asleep
        public string twin = "";       // partner yarn id
    }

    [Serializable]
    public class ObstacleData
    {
        public string type = "sleepingMochi";
        public string size = "Large";  // Large (r 50) | Small (r 28)
        public float x, y;
        public float Radius => size == "Small" ? 28f : 50f;
    }

    [Serializable]
    public class MoveData
    {
        public string yarn;
        public string slot;
    }

    [Serializable]
    public class MetaData
    {
        public int optimal;
        public int startCrossings;
        // written by the Level Editor on save (see Difficulty.cs)
        public float difficulty;        // 1-10
        public int solutions;           // distinct optimal solutions (capped at 9999)
        public int firstMoves;          // legal first moves
        public bool worseBeforeBetter;  // no solution that only ever lowers the crossing count
        public float greedyWin;         // 0-1: chance of winning by always picking a random move that lowers the count
    }
}
