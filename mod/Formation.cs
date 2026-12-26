using System;
using UnityEngine;

namespace BetterTogether
{
    // A group walks close together: one pace, in pairs side by side. The game moves everyone separately (own speed and a random place
    // on the pavement), so right after a citizen's step we correct its velocity and the point it is heading for. The new movement frame
    // has not been drawn yet, so nothing jumps.
    internal static partial class Families
    {
        const float SideOffset = 0.5f, RowOffset = 1.5f;                       // from the middle of the pavement; between pairs
        const float Range = 700f;                                 // further from the camera citizens are not visible; only the waiting stays there (KeepTogether)
#if TEST
        internal static bool FormationOn = true;
        struct Trace { public int code; public uint when; public float gap, tempo; }
        static readonly Trace[] traces = new Trace[262144];
#endif

        // CitizenManager.SimulationStepImpl does 1/16 of the citizen array per frame: 4096 in the plain game, 16384 with the raised limit
        // (Limit Changer). The size is taken from the game; a hard-coded 4096 skipped most people there.
        static uint stepSize = 4096u;
        static int StepSlot(ushort id) => (int)((uint)id / stepSize);

        internal static void Formation(uint frame)
        {
#if TEST
            if (!FormationOn) return;
#endif
            int now = (int)(frame & 15u);
            stepSize = (uint)Game.CM.m_instances.m_buffer.Length / 16u;
            var citizens = Game.CM.m_citizens.m_buffer;
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                if ((g.stepFrames >> now & 1) == 0) continue;         // nobody from the group took a step in this frame
                ushort l = citizens[g.leaderId].m_instance;
                if (l == 0) continue;
                if (StepSlot(l) == now) Adjust(g, -1, l, l, frame);
                for (int k = 0; k < g.members.Count; k++)
                {
                    ushort n = citizens[g.members[k]].m_instance;
                    if (n != 0 && StepSlot(n) == now) Adjust(g, k, n, l, frame);
                }
            }
        }

        static void StoreSteps(WalkingGroup g)
        {
            g.stepFrames = 0;
            if (g.kind == GroupKind.FetchChild) return;
            var citizens = Game.CM.m_citizens.m_buffer;
            ushort n = citizens[g.leaderId].m_instance;
            if (n == 0 || Game.DistanceSq(Game.SM.m_simulationView.m_position, Game.CM.m_instances.m_buffer[n].GetLastFramePosition()) > Range * Range) return;
            g.stepFrames |= 1 << StepSlot(n);
            foreach (uint o in g.members) { n = citizens[o].m_instance; if (n != 0) g.stepFrames |= 1 << StepSlot(n); }
        }

        // Everyone takes their step in a different frame, so we compare positions converted to the same moment.
        static Vector3 PositionNow(ushort id, ref CitizenInstance p, uint frame)
        {
            var f = p.GetLastFrameData();
            return f.m_position + f.m_velocity * (((frame - (uint)StepSlot(id)) & 15u) * 0.0625f);
        }

        static void Adjust(WalkingGroup g, int index, ushort id, ushort leader, uint frame)
        {
            var b = Game.CM.m_instances.m_buffer;
            uint who = index < 0 ? g.leaderId : g.members[index];
            ref CitizenInstance p = ref b[id];
            ref CitizenInstance a = ref b[leader];
#if TEST
            traces[id].code = 1; traces[id].when = frame;
#endif
            if (!IsWalking(who, ref p) || p.m_lastFrame != (byte)((frame >> 4) & 3u) || !IsWalking(g.leaderId, ref a)) return;
            var f = p.GetLastFrameData();
            Vector3 v = f.m_velocity;
#if TEST
            traces[id].code = 3; traces[id].when = frame;
#endif
            if (v.x * v.x + v.z * v.z < 0.01f) return;
#if TEST
            traces[id].code = 4; traces[id].when = frame;
#endif
            Vector3 heading = a.GetLastFrameData().m_velocity; heading.y = 0f;
            if (heading.sqrMagnitude < 0.04f) { heading = a.GetLastFrameData().m_rotation * Vector3.forward; heading.y = 0f; }
            heading.Normalize();
            Vector3 leaderNow = PositionNow(leader, ref a, frame);
            bool onCrossing = (p.m_pathPositionIndex & 1) != 0;     // nobody slows down on a crossing
            // Together about 2/3 of the difference is gone per step. The strength is in metres, not in percent of the speed: at a fast pace percentages
            // overshot and people kept overtaking each other and falling behind in turns.
            float speed = Mathf.Sqrt(v.x * v.x + v.z * v.z), tempo;
            if (index < 0)
            {
                float gap = 0f; bool anyone = false;
                for (int i = 0; i < g.members.Count; i++)
                {
                    ushort n = Game.CM.m_citizens.m_buffer[g.members[i]].m_instance;
                    if (n == 0 || !IsWalking(g.members[i], ref b[n])) continue;
                    Vector3 d = leaderNow - PositionNow(n, ref b[n], frame);
                    if (d.x * d.x + d.z * d.z > TooFar * TooFar) continue;
                    anyone = true;
                    gap = Mathf.Max(gap, d.x * heading.x + d.z * heading.z - RowOf(i) * RowOffset);
                }
                if (!anyone) return;
                tempo = onCrossing ? 1f : Mathf.Clamp(1f - 0.33f * (gap - 0.2f) / speed, 0.3f, 1f);
            }
            else
            {
                Vector3 d = leaderNow - PositionNow(id, ref p, frame);
                if (d.x * d.x + d.z * d.z > TooFar * TooFar) return;
                float gap = d.x * heading.x + d.z * heading.z - RowOf(index) * RowOffset;
                tempo = Mathf.Clamp(1f + 0.33f * gap / speed, onCrossing ? 1f : 0.3f, 1.35f);
            }

            Vector3 newVelocity = v * tempo;
#if TEST
            traces[id].code = 9; traces[id].tempo = tempo; traces[id].gap = index < 0 ? -99f : (leaderNow.x - f.m_position.x) * heading.x + (leaderNow.z - f.m_position.z) * heading.z;
#endif
            if (!onCrossing)
            {
                FindPlace(id, index, ref p);
                if (g.members.Count > 1)
                {
                    // The game pushes aside anyone who walks right behind somebody. From three people up the group would spread out because of it.
                    Vector3 c = (Vector3)p.m_targetPos - f.m_position; c.y = 0f;
                    float length = c.magnitude;
                    if (length > 0.5f)
                    {
                        c /= length;
                        float along = newVelocity.x * c.x + newVelocity.z * c.z;
                        if (along > 0f) { newVelocity.x = c.x * along; newVelocity.z = c.z * along; }
                    }
                }
            }
            Store(id, ref p, f, newVelocity);
        }

        static void Store(ushort id, ref CitizenInstance p, CitizenInstance.Frame f, Vector3 newVelocity)
        {
            Vector3 oldPosition = f.m_position;
            f.m_position += (newVelocity - f.m_velocity) * 0.5f;          // the game's step has already added half of the velocity
            f.m_velocity = newVelocity;
            int x0 = CitizenGridCell(oldPosition.x), z0 = CitizenGridCell(oldPosition.z), x1 = CitizenGridCell(f.m_position.x), z1 = CitizenGridCell(f.m_position.z);
            if (x0 != x1 || z0 != z1)
            {
                Game.CM.RemoveFromGrid(id, ref p, x0, z0);
                Game.CM.AddToGrid(id, ref p, x1, z1);
            }
            p.SetLastFrameData(f);
        }

        static int CitizenGridCell(float x) => Mathf.Clamp((int)(x / 8f + 1080f), 0, 2159);   // as in CitizenAI.SimulationStep

        // The leader with the first person, then further pairs behind them.
        static int RowOf(int index) => (index + 1) >> 1;

        // The game picks a random place across the pavement for everyone (CitizenAI.GetPathTargetPosition). If the point is exactly where
        // the game put it, we move it to the place in the pair; any other point is left alone.
        static void FindPlace(ushort id, int index, ref CitizenInstance p)
        {
            if (p.m_path == 0 || (p.m_pathPositionIndex & 1) != 0) return;
            if (!Game.PM.m_pathUnits.m_buffer[p.m_path].GetPosition(p.m_pathPositionIndex >> 1, out var position) || position.m_segment == 0) return;
            var info = Game.NM.m_segments.m_buffer[position.m_segment].Info;
            if ((object)info == null || info.m_lanes == null || position.m_lane >= info.m_lanes.Length) return;
            float width = Mathf.Max(0f, info.m_lanes[position.m_lane].m_width - 1f);
            uint lane = PathManager.GetLaneID(position);
            if (lane == 0) return;
            Game.NM.m_lanes.m_buffer[lane].CalculatePositionAndDirection(p.m_lastPathOffset * (1f / 255f), out Vector3 middle, out Vector3 dir);
            float randomOffset = new ColossalFramework.Math.Randomizer(id).Int32(-500, 500) * 0.001f * width;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            float dx = p.m_targetPos.x - middle.x, dz = p.m_targetPos.z - middle.z;
            float currentOffset = dx * side.x + dz * side.z;
            if (Mathf.Abs(dx * dx + dz * dz - currentOffset * currentOffset) > 0.01f || Mathf.Abs(Mathf.Abs(currentOffset) - Mathf.Abs(randomOffset)) > 0.02f) return;
            // Walking towards a larger offset → "to the right" is +side, the other way → −side.
            float sideSign = position.m_offset >= p.m_lastPathOffset ? 1f : -1f;
            if (position.m_offset == p.m_lastPathOffset && Mathf.Abs(randomOffset) > 0.02f) sideSign = currentOffset * randomOffset >= 0f ? 1f : -1f;
            float wantedOffset = (width < 0.4f ? 0.35f : SideOffset) * ((index & 1) != 0 ? 1f : -1f) * sideSign;
            p.m_targetPos.x = middle.x + side.x * wantedOffset;
            p.m_targetPos.z = middle.z + side.z * wantedOffset;
        }

#if TEST
        // How far from the leader the people of the same group walk (only those on the pavement).
        static string Describe(ushort id, uint frame, ref CitizenInstance p)
        {
            var f = p.GetLastFrameData(); var s = traces[id];
            return id + "[code " + s.code + " from " + (frame - s.when) + " pace " + s.tempo.ToString("0.00") + " v " + f.m_velocity.magnitude.ToString("0.00") + " ind " + p.m_pathPositionIndex + " off " + p.m_lastPathOffset + " target " + ((Vector3)p.m_targetPos - f.m_position).magnitude.ToString("0.0") + " wait " + p.m_waitCounter + " fl " + p.m_flags + "]";
        }
        internal static string Details()
        {
            var w = new System.Text.StringBuilder("trace:"); uint frame = Game.SM.m_currentFrameIndex; var b = Game.CM.m_instances.m_buffer; var citizens = Game.CM.m_citizens.m_buffer; int lines = 0;
            foreach (var g in groups)
            {
                ushort a = citizens[g.leaderId].m_instance;
                if (g.kind == GroupKind.FetchChild || frame - g.since < 600u || a == 0 || !IsWalking(g.leaderId, ref b[a]) || g.members.Count == 0) continue;
                Vector3 leaderPosition = PositionNow(a, ref b[a], frame); ushort i = citizens[g.members[0]].m_instance;
                if (Game.DistanceSq(leaderPosition, Game.SM.m_simulationView.m_position) > Range * Range || i == 0 || !IsWalking(g.members[0], ref b[i])) continue;
                Vector3 d = leaderPosition - PositionNow(i, ref b[i], frame), k = b[a].GetLastFrameData().m_rotation * Vector3.forward;
                float along = d.x * k.x + d.z * k.z, across = d.x * k.z - d.z * k.x;
                w.Append("\n  ").Append(g.kind).Append(" people ").Append(g.members.Count + 1).Append(" along ").Append(along.ToString("0.0")).Append(" across ").Append(across.ToString("0.0")).Append(" height ").Append(d.y.ToString("0.0")).Append(" waits ").Append(g.waitCount).Append(" frames ").Append(g.stepFrames.ToString("X")).Append(" P ").Append(Describe(a, frame, ref b[a])).Append(" O ").Append(Describe(i, frame, ref b[i]));
                if (++lines >= 45) break;
            }
            return w.ToString();
        }

        internal static string Spacing()
        {
            var l = new System.Collections.Generic.List<float>(); var farthest = new System.Collections.Generic.List<float>();
            uint frame = Game.SM.m_currentFrameIndex; var b = Game.CM.m_instances.m_buffer; var citizens = Game.CM.m_citizens.m_buffer; int pairs = 0, pairCount = 0, overlapping = 0; var visible = new System.Collections.Generic.List<float>(); var byCategory = new System.Collections.Generic.List<float>[4]; for (int q = 0; q < 4; q++) byCategory[q] = new System.Collections.Generic.List<float>(); float speedSum = 0f; var camera = Game.SM.m_simulationView.m_position; var here = new System.Collections.Generic.List<Vector3>();
            foreach (var g in groups)
            {
                ushort a = citizens[g.leaderId].m_instance;
                if (g.kind == GroupKind.FetchChild || frame - g.since < 600u || a == 0 || !IsWalking(g.leaderId, ref b[a])) continue;
                Vector3 leaderPosition = PositionNow(a, ref b[a], frame); float max = 0f; int n = 0; here.Clear(); here.Add(leaderPosition);
                foreach (uint o in g.members)
                {
                    ushort i = citizens[o].m_instance; if (i == 0 || !IsWalking(o, ref b[i])) continue;
                    float d = Mathf.Sqrt(Game.DistanceSq(leaderPosition, PositionNow(i, ref b[i], frame)));
                    var pi = PositionNow(i, ref b[i], frame); if (Game.DistanceSq(leaderPosition, camera) < Range * Range) foreach (var q in here) { pairCount++; if (Game.DistanceSq(q, pi) < 0.6f * 0.6f) overlapping++; } here.Add(pi);
                    l.Add(d); speedSum += b[i].GetLastFrameData().m_velocity.magnitude; if (Game.DistanceSq(leaderPosition, camera) < Range * Range) { visible.Add(d); bool standing = b[a].GetLastFrameData().m_velocity.sqrMagnitude < 0.01f || b[i].GetLastFrameData().m_velocity.sqrMagnitude < 0.01f; byCategory[((b[a].m_pathPositionIndex | b[i].m_pathPositionIndex) & 1) != 0 ? 1 : standing ? 2 : 3].Add(d); } max = Mathf.Max(max, d); n++;
                }
                if (n > 0) { farthest.Add(max); if (n == 1) pairs++; }
            }
            return "formation " + (FormationOn ? 1 : 0) + ": person-leader " + Distribution(l) + " | near the camera " + Distribution(visible) + " | on a crossing " + Distribution(byCategory[1]) + " | somebody stands " + Distribution(byCategory[2]) + " | WALKING " + Distribution(byCategory[3]) + " | average speed " + (l.Count == 0 ? 0f : speedSum / l.Count).ToString("0.00") + " m/step | farthest in the group " + Distribution(farthest) + ", groups of two " + pairs + ", overlapping (under 0.6 m) pairs " + overlapping + " of " + pairCount;
        }
        static string Distribution(System.Collections.Generic.List<float> l)
        {
            if (l.Count == 0) return "none"; l.Sort(); int a = 0, c = 0, d = 0, e = 0;
            foreach (float x in l) { if (x <= 2f) a++; if (x <= 3.5f) c++; if (x > 5f) d++; if (x > 20f) e++; }
            return l.Count + " people, median " + l[l.Count / 2].ToString("0.0") + " m, 90% within " + l[l.Count * 9 / 10].ToString("0.0") + " m, within 2 m " + a * 100 / l.Count + "%, within 3.5 m " + c * 100 / l.Count + "%, over 5 m " + d * 100 / l.Count + "%, over 20 m " + e * 100 / l.Count + "%";
        }
#endif
    }
}
