using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace MFR.Core.Net
{
    /// <summary>Compact binary encoding for every network message. Bad input decodes to null, never throws.</summary>
    public static class NetCodec
    {
        public static byte[] Encode(NetMessage msg)
        {
            using (var ms = new MemoryStream(256))
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)msg.Type);
                switch (msg)
                {
                    case HelloMessage h:
                        WriteString(w, h.Name, 24);
                        w.Write(h.Token);
                        w.Write(h.Rating);
                        WriteLoadout(w, h.Loadout);
                        WriteString(w, h.RoomCode, 8);
                        break;
                    case LobbyStateMessage s:
                        WriteString(w, s.RoomCode, 8);
                        w.Write((byte)s.Mode);
                        w.Write(s.Minutes);
                        w.Write(s.YourSlot);
                        w.Write(s.InMatch);
                        w.Write(s.TeamSize);
                        foreach (var slot in s.Slots)
                        {
                            byte flags = (byte)((slot.Occupied ? 1 : 0) | (slot.Connected ? 2 : 0) | (slot.Ready ? 4 : 0));
                            w.Write(flags);
                            if (!slot.Occupied) continue;
                            WriteString(w, slot.Name, 24);
                            w.Write(slot.Rating);
                            WriteLoadout(w, slot.Loadout);
                        }
                        break;
                    case TeamPickMessage t: w.Write((byte)t.Team); break;
                    case ReadyMessage r: w.Write(r.Ready); break;
                    case StartMatchMessage st:
                        w.Write(st.Seed);
                        w.Write(st.MatchSeconds);
                        w.Write((byte)st.Mode);
                        w.Write(st.YourSlot);
                        w.Write(st.TeamSize);
                        break;
                    case InputMessage im:
                        w.Write(im.Seq);
                        w.Write((byte)im.Inputs.Count);
                        foreach (var si in im.Inputs)
                        {
                            w.Write(si.Seq);
                            WriteInput(w, si.Input);
                        }
                        break;
                    case SnapshotMessage sm:
                        w.Write(sm.AckSeq);
                        WriteSnapshot(w, sm.Snapshot);
                        break;
                    case KickMessage k: WriteString(w, k.Reason, 64); break;
                    case SetTeamSizeMessage ts: w.Write(ts.TeamSize); break;
                    case LeaveMessage _:
                    case BackToLobbyMessage _:
                        break;
                    default: throw new ArgumentException("unknown message " + msg.GetType().Name);
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        public static NetMessage Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    var type = (MessageType)r.ReadByte();
                    NetMessage result;
                    switch (type)
                    {
                        case MessageType.Hello:
                            result = new HelloMessage { Name = ReadString(r, 24), Token = r.ReadInt64(), Rating = r.ReadInt32(), Loadout = ReadLoadout(r), RoomCode = ReadString(r, 8) };
                            break;
                        case MessageType.LobbyState:
                        {
                            var s = new LobbyStateMessage { RoomCode = ReadString(r, 8), Mode = (MatchMode)r.ReadByte(), Minutes = r.ReadByte(), YourSlot = r.ReadSByte(), InMatch = r.ReadBoolean(), TeamSize = r.ReadByte() };
                            foreach (var slot in s.Slots)
                            {
                                byte f = r.ReadByte();
                                slot.Occupied = (f & 1) != 0;
                                slot.Connected = (f & 2) != 0;
                                slot.Ready = (f & 4) != 0;
                                if (!slot.Occupied) continue;
                                slot.Name = ReadString(r, 24);
                                slot.Rating = r.ReadInt32();
                                slot.Loadout = ReadLoadout(r);
                            }
                            result = s;
                            break;
                        }
                        case MessageType.TeamPick: result = new TeamPickMessage { Team = (Team)r.ReadByte() }; break;
                        case MessageType.Ready: result = new ReadyMessage { Ready = r.ReadBoolean() }; break;
                        case MessageType.StartMatch:
                            result = new StartMatchMessage { Seed = r.ReadInt32(), MatchSeconds = r.ReadSingle(), Mode = (MatchMode)r.ReadByte(), YourSlot = r.ReadSByte(), TeamSize = r.ReadByte() };
                            break;
                        case MessageType.Input:
                        {
                            var im = new InputMessage { Seq = r.ReadInt32() };
                            int n = r.ReadByte();
                            if (n > 16) return null;
                            for (int i = 0; i < n; i++) im.Inputs.Add(new SeqInput(r.ReadInt32(), ReadInput(r)));
                            result = im;
                            break;
                        }
                        case MessageType.Snapshot:
                        {
                            var sm = new SnapshotMessage { AckSeq = r.ReadInt32() };
                            ReadSnapshot(r, sm.Snapshot);
                            result = sm;
                            break;
                        }
                        case MessageType.Kick: result = new KickMessage { Reason = ReadString(r, 64) }; break;
                        case MessageType.Leave: result = new LeaveMessage(); break;
                        case MessageType.SetTeamSize: result = new SetTeamSizeMessage { TeamSize = r.ReadByte() }; break;
                        case MessageType.BackToLobby: result = new BackToLobbyMessage(); break;
                        default: return null;
                    }
                    return ms.Position == ms.Length ? result : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void WriteString(BinaryWriter w, string s, int max)
        {
            s = s ?? "";
            if (s.Length > max) s = s.Substring(0, max);
            w.Write(s);
        }

        private static string ReadString(BinaryReader r, int max)
        {
            string s = r.ReadString();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        private static void WriteLoadout(BinaryWriter w, Loadout l)
        {
            w.Write(l.HairStyle); w.Write(l.HairColor); w.Write(l.Skin);
            w.Write(l.KitPattern); w.Write(l.Boots); w.Write(l.Accessory);
        }

        private static Loadout ReadLoadout(BinaryReader r) => new Loadout
        {
            HairStyle = r.ReadByte(), HairColor = r.ReadByte(), Skin = r.ReadByte(),
            KitPattern = r.ReadByte(), Boots = r.ReadByte(), Accessory = r.ReadByte(),
        };

        private static sbyte Quantize(float v) => (sbyte)Math.Round(VecUtil.Clamp(v, -1f, 1f) * 127f);

        private static void WriteInput(BinaryWriter w, PlayerInput i)
        {
            w.Write(Quantize(i.Move.X));
            w.Write(Quantize(i.Move.Y));
            byte f = (byte)((i.Sprint ? 1 : 0) | (i.PassPressed ? 2 : 0) | (i.ShootHeld ? 4 : 0) | (i.TacklePressed ? 8 : 0) | (i.SwitchPressed ? 16 : 0) | (i.SkillPressed ? 32 : 0));
            w.Write(f);
        }

        private static PlayerInput ReadInput(BinaryReader r)
        {
            var move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            byte f = r.ReadByte();
            return new PlayerInput
            {
                Move = move,
                Sprint = (f & 1) != 0,
                PassPressed = (f & 2) != 0,
                ShootHeld = (f & 4) != 0,
                TacklePressed = (f & 8) != 0,
                SwitchPressed = (f & 16) != 0,
                SkillPressed = (f & 32) != 0,
            };
        }

        private static void W(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
        private static void W(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        private static Vector2 R2(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());
        private static Vector3 R3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private const int OptionalCount = 10;

        private static bool HasOptional(PlayerState p, int k)
        {
            switch (k)
            {
                case 0: return p.Vel != Vector2.Zero;
                case 1: return p.StunTimer != 0f;
                case 2: return p.TackleCooldown != 0f;
                case 3: return p.KickLockout != 0f;
                case 4: return p.ShootCharge != 0f;
                case 5: return p.Action != PlayerAction.None || p.ActionTimer != 0f || p.ActionDir != Vector2.Zero;
                case 6: return p.SkillCooldown != 0f;
                case 7: return p.EvadeTimer != 0f;
                case 8: return p.HoldTime != 0f;
                default: return p.TouchPhase != 0f;
            }
        }

        private static void WriteSnapshot(BinaryWriter w, MatchSnapshot s)
        {
            w.Write(s.Tick);
            w.Write((byte)s.Phase);
            w.Write(s.PhaseTimer);
            w.Write(s.TicksRemaining);
            w.Write(s.ScoreBlue); w.Write(s.ScoreRed);
            w.Write((byte)s.KickoffTeam);
            w.Write((short)s.KickoffCount);
            w.Write(s.Owner); w.Write(s.LastTouch); w.Write(s.LastScorer); w.Write(s.LastGoalTeam);
            w.Write(s.PassTarget); w.Write(s.PassTimer);
            W(w, s.BallPos); W(w, s.BallVel);
            w.Write(s.Extra);
            w.Write(s.SoGoalsBlue); w.Write(s.SoGoalsRed); w.Write(s.SoKicksBlue); w.Write(s.SoKicksRed);
            w.Write(s.SoKickingTeam); w.Write(s.SoStage); w.Write(s.SoKicker); w.Write(s.SoKeeper); w.Write(s.SoDive); w.Write(s.SoLastScored); w.Write(s.SoTimer);
            w.Write(s.BallSpin);
            foreach (var p in s.Players)
            {
                // Benched slots send one byte; for the rest only timers that are running (most are zero).
                w.Write((byte)((p.Sprinting ? 1 : 0) | (p.Exhausted ? 2 : 0) | (p.Active ? 4 : 0)));
                if (!p.Active) continue;
                W(w, p.Pos); W(w, p.Facing); w.Write(p.Stamina);
                ushort mask = 0;
                for (int k = 0; k < OptionalCount; k++) if (HasOptional(p, k)) mask |= (ushort)(1 << k);
                w.Write(mask);
                if ((mask & 1) != 0) W(w, p.Vel);
                if ((mask & 2) != 0) w.Write(p.StunTimer);
                if ((mask & 4) != 0) w.Write(p.TackleCooldown);
                if ((mask & 8) != 0) w.Write(p.KickLockout);
                if ((mask & 16) != 0) w.Write(p.ShootCharge);
                if ((mask & 32) != 0) { w.Write((byte)p.Action); w.Write(p.ActionTimer); W(w, p.ActionDir); }
                if ((mask & 64) != 0) w.Write(p.SkillCooldown);
                if ((mask & 128) != 0) w.Write(p.EvadeTimer);
                if ((mask & 256) != 0) w.Write(p.HoldTime);
                if ((mask & 512) != 0) w.Write(p.TouchPhase);
            }
            for (int t = 0; t < 2; t++) { w.Write(s.Shots[t]); w.Write(s.Passes[t]); w.Write(s.Tackles[t]); w.Write(s.Saves[t]); w.Write(s.Skills[t]); }
            w.Write((byte)Math.Min(255, s.Events.Count));
            for (int i = 0; i < Math.Min(255, s.Events.Count); i++)
            {
                w.Write((byte)s.Events[i].Type); w.Write(s.Events[i].A); w.Write(s.Events[i].B);
            }
        }

        private static void ReadSnapshot(BinaryReader r, MatchSnapshot s)
        {
            s.Tick = r.ReadInt32();
            s.Phase = (MatchPhase)r.ReadByte();
            s.PhaseTimer = r.ReadSingle();
            s.TicksRemaining = r.ReadInt32();
            s.ScoreBlue = r.ReadByte(); s.ScoreRed = r.ReadByte();
            s.KickoffTeam = (Team)r.ReadByte();
            s.KickoffCount = r.ReadInt16();
            s.Owner = r.ReadSByte(); s.LastTouch = r.ReadSByte(); s.LastScorer = r.ReadSByte(); s.LastGoalTeam = r.ReadSByte();
            s.PassTarget = r.ReadSByte(); s.PassTimer = r.ReadSingle();
            s.BallPos = R3(r); s.BallVel = R3(r);
            s.Extra = r.ReadByte();
            s.SoGoalsBlue = r.ReadByte(); s.SoGoalsRed = r.ReadByte(); s.SoKicksBlue = r.ReadByte(); s.SoKicksRed = r.ReadByte();
            s.SoKickingTeam = r.ReadByte(); s.SoStage = r.ReadByte(); s.SoKicker = r.ReadByte(); s.SoKeeper = r.ReadByte(); s.SoDive = r.ReadSByte(); s.SoLastScored = r.ReadBoolean(); s.SoTimer = r.ReadSingle();
            s.BallSpin = r.ReadSingle();
            foreach (var p in s.Players)
            {
                byte f = r.ReadByte();
                p.Sprinting = (f & 1) != 0;
                p.Exhausted = (f & 2) != 0;
                p.Active = (f & 4) != 0;
                if (!p.Active) continue;
                p.Pos = R2(r); p.Facing = R2(r); p.Stamina = r.ReadSingle();
                int mask = r.ReadUInt16();
                p.Vel = (mask & 1) != 0 ? R2(r) : Vector2.Zero;
                p.StunTimer = (mask & 2) != 0 ? r.ReadSingle() : 0f;
                p.TackleCooldown = (mask & 4) != 0 ? r.ReadSingle() : 0f;
                p.KickLockout = (mask & 8) != 0 ? r.ReadSingle() : 0f;
                p.ShootCharge = (mask & 16) != 0 ? r.ReadSingle() : 0f;
                if ((mask & 32) != 0) { p.Action = (PlayerAction)r.ReadByte(); p.ActionTimer = r.ReadSingle(); p.ActionDir = R2(r); }
                else { p.Action = PlayerAction.None; p.ActionTimer = 0f; p.ActionDir = Vector2.Zero; }
                p.SkillCooldown = (mask & 64) != 0 ? r.ReadSingle() : 0f;
                p.EvadeTimer = (mask & 128) != 0 ? r.ReadSingle() : 0f;
                p.HoldTime = (mask & 256) != 0 ? r.ReadSingle() : 0f;
                p.TouchPhase = (mask & 512) != 0 ? r.ReadSingle() : 0f;
            }
            for (int t = 0; t < 2; t++) { s.Shots[t] = r.ReadInt16(); s.Passes[t] = r.ReadInt16(); s.Tackles[t] = r.ReadInt16(); s.Saves[t] = r.ReadInt16(); s.Skills[t] = r.ReadInt16(); }
            int n = r.ReadByte();
            s.Events.Clear();
            for (int i = 0; i < n; i++) s.Events.Add(new SimEvent((SimEventType)r.ReadByte(), r.ReadSByte(), r.ReadSByte()));
        }
    }
}
