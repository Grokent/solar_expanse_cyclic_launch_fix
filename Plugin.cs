using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SolarExpanse.CyclicLaunchFix
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "jason.solarexpanse.cycliclaunchfix";
        public const string PluginName = "Cyclic Launch Fix";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            try
            {
                var targetType = AccessTools.TypeByName("Game.UI.Windows.Elements.PlanMissionElements.PMMissionParameter");
                if (targetType == null)
                {
                    Log.LogError("PMMissionParameter not found. Nothing patched.");
                    return;
                }

                var target = AccessTools.Method(targetType, "CheckLV");
                if (target == null)
                {
                    Log.LogError("PMMissionParameter.CheckLV not found. Nothing patched.");
                    return;
                }

                var transpiler = new HarmonyMethod(
                    typeof(CheckLVTranspiler).GetMethod(
                        "Transpiler",
                        BindingFlags.Static | BindingFlags.NonPublic));

                var harmony = new Harmony(PluginGuid);
                harmony.Patch(target, transpiler: transpiler);

                Log.LogInfo(PluginName + " " + PluginVersion + " loaded; CheckLV patched.");
            }
            catch (Exception e)
            {
                Log.LogError("Failed to patch CheckLV: " + e);
            }
        }
    }

    /// <summary>
    /// Replaces the single call to Cargo.set_cargoMass inside CheckLV.
    ///
    /// Vanilla code, when a cyclical mission's planned cargo exceeds the launch
    /// vehicle's capacity, does:
    ///
    ///     cargoAll.listCargo[0].cargoMass = min(lvPayload * lvCount, shipCapacity)
    ///
    /// That only fixes the first cargo row. Any additional resource/module rows
    /// keep their full planned mass, so CargoCurrent stays above capacity and
    /// the Next button remains disabled.
    ///
    /// CargoMassDistributor.SetDistributedMass has the same stack signature
    /// (Cargo, double) and redistributes the available capacity across ALL
    /// resource rows, leaving fixed-weight cargo (modules, crew, supplies)
    /// untouched. The rest of CheckLV then performs its normal validation.
    /// </summary>
    internal static class CheckLVTranspiler
    {
        private static readonly MethodInfo Replacement =
            AccessTools.Method(typeof(CargoMassDistributor), nameof(CargoMassDistributor.SetDistributedMass));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo setter = null;
            try
            {
                var cargoType = AccessTools.TypeByName("Game.ObjectInfoDataScripts.Cargo");
                if (cargoType != null)
                    setter = AccessTools.Method(cargoType, "set_cargoMass");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not resolve Cargo.set_cargoMass: " + e);
            }

            if (setter == null)
            {
                Plugin.Log.LogError("Cargo.set_cargoMass not found; CheckLV left unchanged.");
                foreach (var instruction in instructions)
                    yield return instruction;
                yield break;
            }

            var replaced = 0;
            foreach (var instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Callvirt || instruction.opcode == OpCodes.Call)
                    && instruction.operand is MethodInfo method
                    && method.Module == setter.Module
                    && method.MetadataToken == setter.MetadataToken)
                {
                    var call = new CodeInstruction(OpCodes.Call, Replacement);
                    call.labels.AddRange(instruction.labels);
                    call.blocks.AddRange(instruction.blocks);
                    yield return call;
                    replaced++;
                }
                else
                {
                    yield return instruction;
                }
            }

            Plugin.Log.LogInfo("CheckLV transpiler replaced " + replaced + " cargo clamp call(s).");
        }
    }

    /// <summary>
    /// Scales the resource rows of a cyclical mission so their total plus the
    /// fixed-weight cargo fits the launch vehicle's payload limit.
    /// </summary>
    internal static class CargoMassDistributor
    {
        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> FieldCache =
            new Dictionary<Type, Dictionary<string, FieldInfo>>();

        private static readonly Dictionary<Type, PropertyInfo> MassPropertyCache =
            new Dictionary<Type, PropertyInfo>();

        public static void SetDistributedMass(object cargo, double target)
        {
            try
            {
                Distribute(cargo, target);
            }
            catch (Exception e)
            {
                if (Plugin.Log != null)
                    Plugin.Log.LogError("Distributing cyclical cargo mass failed: " + e);
            }
        }

        private static void Distribute(object cargo, double target)
        {
            if (cargo == null || target <= 0.0 || double.IsNaN(target) || double.IsInfinity(target))
                return;

            var cargoAll = GetField(cargo, "cargoAll");
            if (cargoAll == null)
                return;

            var resources = new List<object>();
            var fixedMass = 0.0;
            var resourceMass = 0.0;

            foreach (var listName in new[] { "listCargo", "listCargoToOrbit", "listCargoGravityAssists" })
            {
                var list = GetField(cargoAll, listName) as IList;
                if (list == null)
                    continue;

                foreach (var item in list)
                {
                    if (item == null)
                        continue;

                    // CargoAll.CargoCurrent skips gravity-assist cargo flagged for
                    // "send on orbit when A->B->C"; mirror that here.
                    if (listName == "listCargoGravityAssists" && ToBool(GetField(item, "sendOnOrbitWhenAtoBtoC")))
                        continue;

                    var mass = GetMass(item);
                    if (IsResource(item))
                    {
                        resources.Add(item);
                        resourceMass += mass;
                    }
                    else
                    {
                        fixedMass += mass;
                    }
                }
            }

            if (resources.Count == 0 || resourceMass <= 0.0)
                return;

            var available = target - fixedMass;
            if (available <= 0.0)
                return; // fixed-weight cargo alone exceeds the LV; let validation fail

            if (resourceMass <= available)
                return; // already fits

            // Leave a small margin so floating-point rounding cannot re-trigger
            // the vanilla clamp on the final equality check.
            var scale = Math.Max(0.0, (available - 0.001) / resourceMass);
            foreach (var item in resources)
                SetMass(item, GetMass(item) * scale);

            if (Plugin.Log != null)
            {
                Plugin.Log.LogInfo(string.Format(
                    CultureInfo.InvariantCulture,
                    "Cyclical cargo fit: fixed={0:0.###}t, resources={1:0.###}t -> limit={2:0.###}t (scale {3:0.####})",
                    fixedMass,
                    resourceMass,
                    target,
                    scale));
            }
        }

        private static bool IsResource(object cargo)
        {
            // resourceTypeType == 2 is a space module (see PMMissionParameter.CheckCargo).
            if (ToInt(GetField(cargo, "resourceTypeType")) == 2)
                return false;

            if (ToBool(GetField(cargo, "crew")))
                return false;

            if (ToBool(GetField(cargo, "isCargoFuelSpecial")))
                return false;

            if (ToBool(GetField(cargo, "isCargoLifeSupportSpecial")))
                return false;

            return true;
        }

        private static double GetMass(object cargo)
        {
            var property = GetMassProperty(cargo.GetType());
            return property == null
                ? 0.0
                : Convert.ToDouble(property.GetValue(cargo, null), CultureInfo.InvariantCulture);
        }

        private static void SetMass(object cargo, double value)
        {
            var property = GetMassProperty(cargo.GetType());
            if (property != null && property.CanWrite)
                property.SetValue(cargo, value, null);
        }

        private static PropertyInfo GetMassProperty(Type type)
        {
            lock (MassPropertyCache)
            {
                if (MassPropertyCache.TryGetValue(type, out var cached))
                    return cached;

                var property = type.GetProperty(
                    "cargoMass",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                MassPropertyCache[type] = property;
                return property;
            }
        }

        private static object GetField(object instance, string name)
        {
            var field = GetFieldInfo(instance.GetType(), name);
            return field == null ? null : field.GetValue(instance);
        }

        private static FieldInfo GetFieldInfo(Type type, string name)
        {
            lock (FieldCache)
            {
                if (!FieldCache.TryGetValue(type, out var byName))
                {
                    byName = new Dictionary<string, FieldInfo>();
                    FieldCache[type] = byName;
                }

                if (byName.TryGetValue(name, out var cached))
                    return cached;

                FieldInfo field = null;
                for (var current = type; current != null && field == null; current = current.BaseType)
                {
                    field = current.GetField(
                        name,
                        BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Instance | BindingFlags.DeclaredOnly);
                }

                byName[name] = field;
                return field;
            }
        }

        private static bool ToBool(object value)
        {
            return value is bool b && b;
        }

        private static int ToInt(object value)
        {
            return value == null ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
    }
}
