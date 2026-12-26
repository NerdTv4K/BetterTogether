using System;
using System.Reflection;
using ColossalFramework.Plugins;
using UnityEngine;

namespace BetterTogether
{
    // Real Time plans people's days itself (shifts, sleep, lessons). We ask it through RealTime.Integration.RealTimeBridge instead of guessing.
    // Without Real Time every answer is "yes". An older Real Time (without these functions): children are driven to school only in the morning, the rest as before.
    internal static class RealTimeSupport
    {
        delegate bool WorkHours(uint o, out float begin, out float end);
        delegate void SchoolHoursCall(out float begin, out float end);

        static bool installed;
        static Func<uint, bool> isAvailable;
        static WorkHours workHours;
        static SchoolHoursCall schoolHours;
        static Func<bool> weekend;
#if TEST
        internal static bool IsPresent => installed;
        internal static int BusyCount, DifferentShift, OutsideSchoolHours, SameShiftCount;
#endif

        internal static void Detect()
        {
            installed = false; isAvailable = null; workHours = null; schoolHours = null; weekend = null;
            Type bridge = null;
            foreach (var m in PluginManager.instance.GetPluginsInfo())
            {
                if (!m.isEnabled) continue;
                foreach (var a in m.GetAssemblies())
                    if (a.GetName().Name == "RealTime") { installed = true; bridge = a.GetType("RealTime.Integration.RealTimeBridge", false); }
            }
            if (!installed) return;
            int version = 0;
            try
            {
                var w = bridge?.GetMethod("GetApiVersion", BindingFlags.Public | BindingFlags.Static);
                if (w != null) version = (int)w.Invoke(null, null);
                if (version >= 1)
                {
                    schoolHours = BindMethod<SchoolHoursCall>(bridge, "GetSchoolOperationHours");
                    weekend = BindMethod<Func<bool>>(bridge, "IsWeekend");
                }
                if (version >= 2)
                {
                    isAvailable = BindMethod<Func<uint, bool>>(bridge, "IsCitizenAvailable");
                    workHours = BindMethod<WorkHours>(bridge, "GetCitizenWorkHours");
                }
            }
            catch (Exception e) { Broken(e); }
            Debug.Log("[Better Together] Real Time: " + (isAvailable != null && workHours != null ? "day plan, shifts and lessons" : schoolHours != null ? "school hours only" : "not connected") + " (API " + version + ")"
                      + ", daily walks off (the day plan belongs to Real Time)");
        }

        internal static bool IsInstalled => installed;
        // With Real Time enabled there are never daily walks (exercise, evening walks), in any API version:
        // Real Time plans people's days itself and has its own activities (agreed with its author, 26.12.2026).
#if TEST
        internal static bool ForceWalks;    // test: walks despite Real Time
        internal static bool WalksAllowed => !installed || ForceWalks;
#else
        internal static bool WalksAllowed => !installed;
#endif

        static T BindMethod<T>(Type t, string name) where T : class =>
            Delegate.CreateDelegate(typeof(T), t.GetMethod(name, BindingFlags.Public | BindingFlags.Static)) as T;

        static void Broken(Exception e)
        {
            isAvailable = null; workHours = null; schoolHours = null; weekend = null;
            Debug.LogWarning("[Better Together] Real Time does not respond, going on without its day plan: " + e.Message);
        }

        // The same clock as Real Time; m_currentDayTimeHour stays at 12 when nights are off.
        static float Now => (float)Game.SM.m_currentGameTime.TimeOfDay.TotalHours;
        // Hours from a to b, from −12 to 12 (a night shift goes past midnight).
        static float HoursBetween(float a, float b) => Mathf.Repeat(b - a + 12f, 24f) - 12f;

        // Somebody is at home: may they be taken out together (not asleep and nothing planned soon).
        internal static bool CanGoOut(uint o)
        {
            if (isAvailable == null) return true;
            try
            {
                if (isAvailable(o)) return true;
#if TEST
                BusyCount++;
#endif
                return false;
            }
            catch (Exception e) { Broken(e); return true; }
        }

        const float MaxEarly = 2f, MaxLate = 0.5f, ShiftTolerance = 0.75f;

        // Shared ride: the same shift as the driver, and a time when this person would be travelling anyway.
        internal static bool SameShift(uint driver, uint o, bool toWork)
        {
            if (workHours == null || isAvailable == null) return true;
            try
            {
                bool agreed = false;
                if (workHours(driver, out float driverBegin, out float driverEnd) && workHours(o, out float begin, out float end))
                {
                    if (toWork)
                    {
                        float until = HoursBetween(Now, begin);
                        // Real Time treats somebody who starts work in a moment as busy. If they are "available" at this time, they have the day off.
                        agreed = Mathf.Abs(HoursBetween(driverBegin, begin)) <= ShiftTolerance && until <= MaxEarly && until >= -MaxLate && !isAvailable(o);
                    }
                    else
                    {
                        float after = HoursBetween(end, Now);
                        agreed = Mathf.Abs(HoursBetween(driverEnd, end)) <= ShiftTolerance && after >= -0.25f && after <= MaxEarly;
                    }
                }
#if TEST
                if (agreed) SameShiftCount++; else DifferentShift++;
#endif
                return agreed;
            }
            catch (Exception e) { Broken(e); return true; }
        }

        // Whether this child should be going to school now (or whether lessons are already over).
        internal static bool IsSchoolTime(uint child, bool toSchool)
        {
            if (!installed) return true;
            try
            {
                bool agreed;
                float begin = 0f, end = 0f;
                if (workHours != null)
                    agreed = !(toSchool && weekend()) && workHours(child, out begin, out end) && IsTimeFor(begin, end, toSchool);
                else if (!toSchool) agreed = true;
                else if (schoolHours != null)
                {
                    agreed = !weekend();
                    if (agreed) { SchoolHours(out begin, out end); agreed = IsTimeFor(begin, end, true); }
                }
                else agreed = Now >= 4f && Now < 10f;
#if TEST
                if (!agreed) OutsideSchoolHours++;
#endif
                return agreed;
            }
            catch (Exception e) { Broken(e); return true; }
        }

        static bool IsTimeFor(float begin, float end, bool toSchool)
        {
            float until = HoursBetween(Now, begin);
            return toSchool ? until <= 3f && until >= -MaxLate : HoursBetween(end, Now) >= -0.25f;
        }

        // GetSchoolOperationHours writes to the log on every call, so we ask at most about once a minute.
        static float schoolBegin, schoolEnd; static uint askedAt; static bool known;
        static void SchoolHours(out float begin, out float end)
        {
            uint k = Game.SM.m_currentFrameIndex;
            if (!known || k - askedAt > 4096u) { schoolHours(out schoolBegin, out schoolEnd); askedAt = k; known = true; }
            begin = schoolBegin; end = schoolEnd;
        }
    }
}
