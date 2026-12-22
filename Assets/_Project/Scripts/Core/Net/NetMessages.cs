using System.Collections.Generic;

namespace MFR.Core.Net
{
    public enum MatchMode : byte { Practice, Quick, Friends, Ranked }

    public enum MessageType : byte
    {
        Hello = 1,
        LobbyState = 2,
        TeamPick = 3,
        Ready = 4,
        StartMatch = 5,
        Input = 6,
        Snapshot = 7,
        Leave = 8,
        SetTeamSize = 11,
        Kick = 9,
        BackToLobby = 10,
    }

    /// <summary>The cosmetic choices a player shows to others (indices into CosmeticCatalog).</summary>
    public struct Loadout
    {
        public byte HairStyle, HairColor, Skin, KitPattern, Boots, Accessory;
    }

    public abstract class NetMessage
    {
        public abstract MessageType Type { get; }
    }

    /// <summary>Client → server on connect. Token lets a dropped player reclaim their slot.</summary>
    public sealed class HelloMessage : NetMessage
    {
        public override MessageType Type => MessageType.Hello;
        public string Name = "";
        public long Token;
        public int Rating = 1000;
        public Loadout Loadout;
        public string RoomCode = "";
    }

    public sealed class LobbySlot
    {
        public bool Occupied;
        public bool Connected;
        public bool Ready;
        public string Name = "";
        public int Rating = 1000;
        public Loadout Loadout;
        // Server-only, never sent.
        public long Token;
        public int ConnId = -1;
    }

    /// <summary>Server → each client: the room as that client sees it.</summary>
    public sealed class LobbyStateMessage : NetMessage
    {
        public override MessageType Type => MessageType.LobbyState;
        public string RoomCode = "";
        public MatchMode Mode;
        public byte Minutes = 3;
        public sbyte YourSlot = -1;
        public bool InMatch;
        public byte TeamSize = 2;
        /// <summary>One per outfield slot (see Squad: 0,1,4,5 Blue; 2,3,6,7 Red). Keepers are always bots.</summary>
        public readonly LobbySlot[] Slots = NewSlots();

        private static LobbySlot[] NewSlots()
        {
            var a = new LobbySlot[Squad.OutfieldSlots];
            for (int i = 0; i < a.Length; i++) a[i] = new LobbySlot();
            return a;
        }
    }

    public sealed class TeamPickMessage : NetMessage
    {
        public override MessageType Type => MessageType.TeamPick;
        public Team Team;
    }

    public sealed class ReadyMessage : NetMessage
    {
        public override MessageType Type => MessageType.Ready;
        public bool Ready;
    }

    /// <summary>Server → clients: the match starts now with this seed and length.</summary>
    public sealed class StartMatchMessage : NetMessage
    {
        public override MessageType Type => MessageType.StartMatch;
        public int Seed;
        public float MatchSeconds = 180f;
        public MatchMode Mode;
        public sbyte YourSlot = -1;
        public byte TeamSize = 2;
    }

    public struct SeqInput
    {
        public int Seq;
        public PlayerInput Input;
        public SeqInput(int seq, PlayerInput input) { Seq = seq; Input = input; }
    }

    /// <summary>Client → server every tick: its latest inputs, with a few earlier ones repeated against packet loss.</summary>
    public sealed class InputMessage : NetMessage
    {
        public override MessageType Type => MessageType.Input;
        public int Seq;
        public readonly List<SeqInput> Inputs = new List<SeqInput>(4);
    }

    public enum SimEventType : byte { Kick, Tackle, TackleAttempt, Goal, Post, Wall, Phase, FullTime, Slide, Skill, Save }

    /// <summary>A sim event replayed on clients for sound and effects.</summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public sbyte A, B;
        public SimEvent(SimEventType type, int a, int b = 0) { Type = type; A = (sbyte)a; B = (sbyte)b; }
    }

    public sealed class PlayerState
    {
        public System.Numerics.Vector2 Pos, Vel, Facing;
        public float Stamina, StunTimer, TackleCooldown, KickLockout, ShootCharge;
        public bool Sprinting, Exhausted;
        /// <summary>On the pitch in this match (benched slots carry no state).</summary>
        public bool Active;
        public PlayerAction Action;
        public float ActionTimer, SkillCooldown, EvadeTimer, HoldTime, TouchPhase;
        public System.Numerics.Vector2 ActionDir;
    }

    /// <summary>Everything a client needs to draw the match at one server tick.</summary>
    public sealed class MatchSnapshot
    {
        public int Tick;
        public MatchPhase Phase;
        public float PhaseTimer;
        public int TicksRemaining;
        public byte ScoreBlue, ScoreRed;
        public Team KickoffTeam;
        public int KickoffCount;
        public sbyte Owner = -1, LastTouch = -1, LastScorer = -1, LastGoalTeam = -1;
        public sbyte PassTarget = -1;
        public float PassTimer;
        public System.Numerics.Vector3 BallPos, BallVel;
        public byte Extra; // 0 normal, 1 extra time, 2 shootout
        public byte SoGoalsBlue, SoGoalsRed, SoKicksBlue, SoKicksRed, SoKickingTeam, SoStage, SoKicker, SoKeeper;
        public sbyte SoDive;
        public bool SoLastScored;
        public float SoTimer;
        public float BallSpin;
        public readonly PlayerState[] Players = NewPlayers();

        private static PlayerState[] NewPlayers()
        {
            var a = new PlayerState[Squad.MaxPlayers];
            for (int i = 0; i < a.Length; i++) a[i] = new PlayerState();
            return a;
        }
        public readonly short[] Shots = new short[2], Passes = new short[2], Tackles = new short[2], Saves = new short[2], Skills = new short[2];
        public readonly List<SimEvent> Events = new List<SimEvent>();
    }

    public sealed class SnapshotMessage : NetMessage
    {
        public override MessageType Type => MessageType.Snapshot;
        /// <summary>The last input sequence the server applied for this client (for prediction).</summary>
        public int AckSeq;
        public MatchSnapshot Snapshot = new MatchSnapshot();
    }

    public sealed class LeaveMessage : NetMessage
    {
        public override MessageType Type => MessageType.Leave;
    }

    public sealed class KickMessage : NetMessage
    {
        public override MessageType Type => MessageType.Kick;
        public string Reason = "";
    }

    /// <summary>Host → server (own player only): set the room format (1v1 up to 4v4).</summary>
    public sealed class SetTeamSizeMessage : NetMessage
    {
        public override MessageType Type => MessageType.SetTeamSize;
        public byte TeamSize = 2;
    }

    public sealed class BackToLobbyMessage : NetMessage
    {
        public override MessageType Type => MessageType.BackToLobby;
    }
}
