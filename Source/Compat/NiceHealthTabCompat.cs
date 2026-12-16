using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerPanelRethemed.Compat
{
    /// <summary>
    /// 复用 Nice Health Tab 的身体纸娃娃（NiceHealthTab.DollWidget）。
    ///
    /// 不引用 NHT 程序集、不改健康页、不硬依赖：只有 LoadFolders 条件加载的
    /// PrisonerPanelRethemed_NiceHealthTabDoll 这个 RemoteWidgetDef 存在且 NHT 激活时才用反射绑定；
    /// 否则 Available 为 false，囚犯详情里不显示「身体」卡片，布局与没有这个功能时一致。
    /// 绑定与绘制过程中出任何问题都只警告一次并禁用本会话，不向上抛异常。
    /// </summary>
    public static class NiceHealthTabCompat
    {
        public const string DefName = "PrisonerPanelRethemed_NiceHealthTabDoll";

        private const int WarningSalt = 0x4E485444; // "NHTD"
        private const float MinDrawSize = 32f;

        private const BindingFlags FieldFlags = BindingFlags.DeclaredOnly | BindingFlags.Instance
            | BindingFlags.Public | BindingFlags.NonPublic;

        private sealed class BoundField
        {
            public FieldInfo field;
            public string value;
            public MethodInfo method;
            public ParameterInfo[] parameters;
        }

        private static bool initialized;
        private static bool available;
        private static bool disabled;
        private static object instance;
        private static MethodInfo drawMethod;
        private static readonly List<BoundField> boundFields = new List<BoundField>();

        public static bool Available
        {
            get
            {
                if (!initialized)
                {
                    initialized = true;
                    Bind();
                }
                return available && !disabled;
            }
        }

        public static bool ShouldShowFor(Pawn pawn)
        {
            if (!Available || pawn == null || pawn.RaceProps == null)
            {
                return false;
            }
            return pawn.RaceProps.Humanlike && !pawn.NonHumanlikeOrWildMan();
        }

        public static float Draw(Rect rect, Pawn pawn, Thing thingForMedBills)
        {
            if (!Available || pawn == null || instance == null || drawMethod == null)
            {
                return 0f;
            }
            if (rect.width < MinDrawSize || rect.height < MinDrawSize)
            {
                return 0f;
            }
            try
            {
                for (int i = 0; i < boundFields.Count; i++)
                {
                    BoundField bound = boundFields[i];
                    object value = bound.method != null
                        ? InvokeFieldMethod(bound, rect, pawn, thingForMedBills)
                        : ResolveValue(bound.value, rect, pawn, thingForMedBills);
                    if (!bound.field.IsStatic)
                    {
                        bound.field.SetValue(instance, value);
                    }
                }
                drawMethod.Invoke(instance, null);
                return rect.height;
            }
            catch (Exception ex)
            {
                Disable(Unwrap(ex));
                return 0f;
            }
        }

        // ----------------------------------------------------------------- bind

        private static void Bind()
        {
            try
            {
                RemoteWidgetDef def = DefDatabase<RemoteWidgetDef>.GetNamedSilentFail(DefName);
                if (def == null)
                {
                    return;
                }
                if (!def.mod.NullOrEmpty() && !ModsConfig.IsActive(def.mod.Trim()))
                {
                    return;
                }
                if (def.view.NullOrEmpty())
                {
                    Disable(new InvalidOperationException("no <view> class in " + DefName));
                    return;
                }
                Type type = AccessTools.TypeByName(def.view.Trim());
                if (type == null)
                {
                    Disable(new InvalidOperationException("found no class " + def.view));
                    return;
                }
                if (def.draw.NullOrEmpty())
                {
                    Disable(new InvalidOperationException("no <draw> method in " + DefName));
                    return;
                }
                MethodInfo draw = AccessTools.Method(type, def.draw.Trim());
                if (draw == null)
                {
                    Disable(new InvalidOperationException(def.view + " has no method " + def.draw));
                    return;
                }
                List<BoundField> fields = new List<BoundField>();
                if (def.fields != null)
                {
                    for (int i = 0; i < def.fields.Count; i++)
                    {
                        RemoteWidgetField remote = def.fields[i];
                        if (remote == null || remote.field.NullOrEmpty())
                        {
                            continue;
                        }
                        FieldInfo field = FindField(type, remote.field.Trim());
                        if (field == null)
                        {
                            Disable(new InvalidOperationException(
                                def.view + " has no field " + remote.field));
                            return;
                        }
                        MethodInfo valueMethod = null;
                        ParameterInfo[] parameters = null;
                        if (!remote.method.NullOrEmpty())
                        {
                            valueMethod = FindStaticMethod(remote.method.Trim());
                            if (valueMethod == null)
                            {
                                Disable(new InvalidOperationException(
                                    "found no method " + remote.method + " for field " + remote.field));
                                return;
                            }
                            parameters = valueMethod.GetParameters();
                        }
                        fields.Add(new BoundField
                        {
                            field = field,
                            value = remote.value != null ? remote.value.Trim() : null,
                            method = valueMethod,
                            parameters = parameters
                        });
                    }
                }
                object created = draw.IsStatic
                    ? null
                    : Activator.CreateInstance(type, nonPublic: true);
                if (!draw.IsStatic && created == null)
                {
                    Disable(new InvalidOperationException("couldn't create " + def.view));
                    return;
                }
                boundFields.AddRange(fields);
                instance = created;
                drawMethod = draw;
                available = true;
                Log.Message("[PrisonerPanelRethemed] Nice Health Tab doll compat loaded.");
            }
            catch (Exception ex)
            {
                Disable(Unwrap(ex));
            }
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, FieldFlags);
                if (field != null)
                {
                    return field;
                }
            }
            return null;
        }

        private static MethodInfo FindStaticMethod(string path)
        {
            int dot = path.LastIndexOf('.');
            if (dot <= 0 || dot >= path.Length - 1)
            {
                return null;
            }
            string typeName = path.Substring(0, dot);
            string methodName = path.Substring(dot + 1);
            Type type = AccessTools.TypeByName(typeName);
            if (type == null)
            {
                return null;
            }
            for (Type current = type; current != null; current = current.BaseType)
            {
                MethodInfo[] methods = current.GetMethods(
                    BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Public
                    | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name == methodName && !method.IsGenericMethodDefinition
                        && !method.ContainsGenericParameters && method.ReturnType != typeof(void))
                    {
                        return method;
                    }
                }
            }
            return null;
        }

        // --------------------------------------------------------------- values

        private static object InvokeFieldMethod(BoundField bound, Rect rect, Pawn pawn,
            Thing thingForMedBills)
        {
            ParameterInfo[] parameters = bound.parameters;
            object[] args = parameters.Length > 0 ? new object[parameters.Length] : null;
            for (int i = 0; i < parameters.Length; i++)
            {
                object arg;
                if (!TryResolveArg(parameters[i].ParameterType, rect, pawn, thingForMedBills, out arg))
                {
                    throw new InvalidOperationException(
                        "can't fill parameter " + parameters[i].Name + " of " + bound.method.Name);
                }
                args[i] = arg;
            }
            return bound.method.Invoke(null, args);
        }

        private static bool TryResolveArg(Type parameterType, Rect rect, Pawn pawn,
            Thing thingForMedBills, out object value)
        {
            if (parameterType == typeof(Rect))
            {
                value = rect;
                return true;
            }
            if (parameterType == typeof(Pawn))
            {
                value = pawn;
                return true;
            }
            if (parameterType.IsAssignableFrom(typeof(Thing)))
            {
                value = (object)thingForMedBills ?? pawn;
                return true;
            }
            if (parameterType.IsAssignableFrom(typeof(Pawn)))
            {
                value = pawn;
                return true;
            }
            value = null;
            return false;
        }

        private static object ResolveValue(string value, Rect rect, Pawn pawn,
            Thing thingForMedBills)
        {
            if (value.NullOrEmpty())
            {
                return null;
            }
            switch (value.ToLowerInvariant())
            {
                case "rect":
                    return rect;
                case "pawn":
                    return pawn;
                case "thing":
                    return (object)thingForMedBills ?? pawn;
                default:
                    throw new InvalidOperationException("unknown field value " + value);
            }
        }

        private static Exception Unwrap(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null)
            {
                ex = ex.InnerException;
            }
            return ex;
        }

        private static void Disable(Exception ex)
        {
            available = false;
            disabled = true;
            instance = null;
            drawMethod = null;
            boundFields.Clear();
            Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab compat disabled: "
                + (ex != null ? ex.Message : "unknown error"), WarningSalt);
        }
    }
}
