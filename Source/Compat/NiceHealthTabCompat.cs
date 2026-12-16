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
    /// 复用 Nice Health Tab 的身体纸娃娃（NiceHealthTab.DollWidget）和它的手术高亮。
    ///
    /// 不引用 NHT 程序集、不改健康页、不硬依赖：只有 LoadFolders 条件加载的
    /// PrisonerPanelRethemed_NiceHealthTabDoll 这个 RemoteWidgetDef 存在且 NHT 激活时才用反射绑定；
    /// 否则 Available 为 false，手术方案编辑器里不显示「身体」预览栏，布局与没有这个功能时一致。
    /// 绑定与绘制过程中出任何问题都只警告一次并禁用本会话，不向上抛异常。
    /// 手术高亮的绑定是可选的：缺 Operations / SurgeryOption 时只跳过高亮，纸娃娃本身仍可绘制。
    /// </summary>
    public static class NiceHealthTabCompat
    {
        public const string DefName = "PrisonerPanelRethemed_NiceHealthTabDoll";

        private const int WarningSalt = 0x4E485444; // "NHTD"
        private const int OperationWarningSalt = 0x4E48544F; // "NHTO"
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

        // 可选的手术预览绑定：doll.Operations 指向一个缓存的 OperationsTabWidget 实例，
        // 里面的 Selected 指向缓存的 SurgeryOption 实例（Recipe + Part）。
        private static bool operationsBound;
        private static FieldInfo operationsField;
        private static object operationsWidget;
        private static FieldInfo operationsPawnField;
        private static FieldInfo operationsThingField;
        private static FieldInfo operationsSelectedField;
        private static object surgeryOption;
        private static FieldInfo surgeryOptionRecipeField;
        private static FieldInfo surgeryOptionPartField;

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

        /// <summary>按种族判断能否绘制纸娃娃预览（不依赖具体 pawn）。</summary>
        public static bool CanShowRace(ThingDef race)
        {
            return Available && race != null && race.race != null && race.race.Humanlike
                && race.race.body != null;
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
                ApplyFields(rect, pawn, thingForMedBills);
                if (operationsBound)
                {
                    operationsField.SetValue(instance, null);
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

        /// <summary>
        /// 手术方案编辑器的预览：画纸娃娃并按 recipe / part 高亮对应部位与植入物。
        /// recipe 为空时画干净的纸娃娃（无高亮）。不可用、太小或 pawn 为空返回 0。
        /// </summary>
        public static float DrawOperationPreview(Rect rect, Pawn pawn, Thing thingForMedBills,
            RecipeDef recipe, BodyPartRecord part)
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
                ApplyFields(rect, pawn, thingForMedBills);
                if (operationsBound)
                {
                    surgeryOptionRecipeField.SetValue(surgeryOption, recipe);
                    surgeryOptionPartField.SetValue(surgeryOption, part);
                    operationsPawnField.SetValue(operationsWidget, pawn);
                    operationsThingField.SetValue(operationsWidget,
                        thingForMedBills != null ? (object)thingForMedBills : pawn);
                    operationsSelectedField.SetValue(operationsWidget,
                        recipe != null ? surgeryOption : null);
                    operationsField.SetValue(instance, operationsWidget);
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
                BindOperations(def, type);
                Log.Message("[PrisonerPanelRethemed] Nice Health Tab doll compat loaded.");
            }
            catch (Exception ex)
            {
                Disable(Unwrap(ex));
            }
        }

        /// <summary>
        /// 可选绑定：DollWidget.Operations + OperationsTabWidget + SurgeryOption。
        /// 缺字段/类型/构造失败只跳过（高亮退化），不抛异常、不禁用基础纸娃娃。
        /// </summary>
        private static void BindOperations(RemoteWidgetDef def, Type dollType)
        {
            try
            {
                if (def == null || def.operationsField.NullOrEmpty())
                {
                    return;
                }
                FieldInfo opsField = FindField(dollType, def.operationsField.Trim());
                if (opsField == null)
                {
                    return;
                }
                Type opsType = def.operationsWidget.NullOrEmpty()
                    ? null
                    : AccessTools.TypeByName(def.operationsWidget.Trim());
                Type optionType = def.surgeryOption.NullOrEmpty()
                    ? null
                    : AccessTools.TypeByName(def.surgeryOption.Trim());
                if (opsType == null || optionType == null)
                {
                    Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab surgery preview disabled: missing "
                        + (opsType == null ? def.operationsWidget : def.surgeryOption),
                        OperationWarningSalt);
                    return;
                }
                FieldInfo pawnField = FindField(opsType, "Pawn");
                FieldInfo thingField = FindField(opsType, "ThingForMedBills");
                FieldInfo selectedField = FindField(opsType, "Selected");
                FieldInfo recipeField = FindField(optionType, "Recipe");
                FieldInfo partField = FindField(optionType, "Part");
                if (pawnField == null || thingField == null || selectedField == null
                    || recipeField == null || partField == null)
                {
                    Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab surgery preview disabled: "
                        + "operations fields not found", OperationWarningSalt);
                    return;
                }
                object ops = Activator.CreateInstance(opsType, nonPublic: true);
                object option = Activator.CreateInstance(optionType, nonPublic: true);
                if (ops == null || option == null)
                {
                    Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab surgery preview disabled: "
                        + "couldn't create preview objects", OperationWarningSalt);
                    return;
                }
                operationsField = opsField;
                operationsWidget = ops;
                operationsPawnField = pawnField;
                operationsThingField = thingField;
                operationsSelectedField = selectedField;
                surgeryOption = option;
                surgeryOptionRecipeField = recipeField;
                surgeryOptionPartField = partField;
                operationsBound = true;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab surgery preview disabled: "
                    + Unwrap(ex).Message, OperationWarningSalt);
                ClearOperations();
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

        private static void ApplyFields(Rect rect, Pawn pawn, Thing thingForMedBills)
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
        }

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

        private static void ClearOperations()
        {
            operationsBound = false;
            operationsField = null;
            operationsWidget = null;
            operationsPawnField = null;
            operationsThingField = null;
            operationsSelectedField = null;
            surgeryOption = null;
            surgeryOptionRecipeField = null;
            surgeryOptionPartField = null;
        }

        private static void Disable(Exception ex)
        {
            available = false;
            disabled = true;
            instance = null;
            drawMethod = null;
            boundFields.Clear();
            ClearOperations();
            Log.WarningOnce("[PrisonerPanelRethemed] Nice Health Tab compat disabled: "
                + (ex != null ? ex.Message : "unknown error"), WarningSalt);
        }
    }
}
