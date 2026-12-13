using System;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(InfectedEnums.InfectedTrait))]
public class InfectedTraitDrawer : PropertyDrawer
{
    private static readonly string[] Scales =
    {
        "sightScale",
        "hearingScale",
        "noiseAlertScale",
        "speedScale",
        "joinThresholdScale"
    };

    private const float Gap = 2f;

    private static string[] Fields(InfectedEnums.InfectedTraitType t)
    {
        switch (t)
        {
            case InfectedEnums.InfectedTraitType.Screamer:
                return new[] { "screamRadius" };

            case InfectedEnums.InfectedTraitType.VisionCap:
                return new[] { "viewAngle" };

            case InfectedEnums.InfectedTraitType.Stench:
                return new[] { "radius", "strength", "model", "bone" };

            case InfectedEnums.InfectedTraitType.Boils:
                return new[] { "radius", "model", "bone" };

            case InfectedEnums.InfectedTraitType.ExtraLimbs:
            case InfectedEnums.InfectedTraitType.Tentacles:
            case InfectedEnums.InfectedTraitType.BoneSpurs:
            case InfectedEnums.InfectedTraitType.GiantArm:
            case InfectedEnums.InfectedTraitType.FleshWall:
                return new[] { "model", "bone" };

            default:
                return Array.Empty<string>();
        }
    }

    private static InfectedEnums.InfectedTraitType TypeOf(SerializedProperty property)
    {
        var typeProp = property.FindPropertyRelative("type");

        return typeProp != null
            ? (InfectedEnums.InfectedTraitType)typeProp.enumValueIndex
            : InfectedEnums.InfectedTraitType.Loner;
    }

    private static string[] Extras(SerializedProperty property)
    {
        var fields = Fields(TypeOf(property));

        if (Array.IndexOf(fields, "model") >= 0)
            return fields;

        var model = property.FindPropertyRelative("model");

        if (model != null && model.objectReferenceValue != null)
        {
            var result = new string[fields.Length + 2];

            fields.CopyTo(result, 0);

            result[fields.Length] = "model";
            result[fields.Length + 1] = "bone";

            return result;
        }

        return fields;
    }

    private static bool ScalesModified(SerializedProperty property)
    {
        foreach (var scale in Scales)
        {
            var sp = property.FindPropertyRelative(scale);

            if (sp != null && !Mathf.Approximately(sp.floatValue, 1f))
                return true;
        }

        return false;
    }

    private static bool ScalesOpen(SerializedProperty property)
    {
        return TypeOf(property) == InfectedEnums.InfectedTraitType.Modifier ||
               property.isExpanded;
    }

    private static float HeightFor(SerializedProperty property)
    {
        return property != null
            ? EditorGUI.GetPropertyHeight(property, true)
            : 0f;
    }

    public override float GetPropertyHeight(
        SerializedProperty property,
        GUIContent label)
    {
        float line = EditorGUIUtility.singleLineHeight;
        float height = line;

        foreach (var fieldName in Extras(property))
        {
            var sp = property.FindPropertyRelative(fieldName);

            if (sp != null)
                height += Gap + HeightFor(sp);
        }

        height += Gap + line;

        if (ScalesOpen(property))
        {
            foreach (var scale in Scales)
            {
                var sp = property.FindPropertyRelative(scale);

                if (sp != null)
                    height += Gap + HeightFor(sp);
            }
        }

        return height;
    }

    public override void OnGUI(
        Rect position,
        SerializedProperty property,
        GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        float line = EditorGUIUtility.singleLineHeight;

        Rect rowRect = new(
            position.x,
            position.y,
            position.width,
            line);

        var typeProp = property.FindPropertyRelative("type");
        var enabledProp = property.FindPropertyRelative("enabled");

        Rect contentRect = EditorGUI.PrefixLabel(rowRect, label);

        int oldIndent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        float toggleWidth = 70f;

        Rect typeRect = new(
            contentRect.x,
            contentRect.y,
            Mathf.Max(20f, contentRect.width - toggleWidth - 4f),
            line);

        Rect enabledRect = new(
            typeRect.xMax + 4f,
            contentRect.y,
            toggleWidth,
            line);

        if (typeProp != null)
        {
            EditorGUI.PropertyField(
                typeRect,
                typeProp,
                GUIContent.none);
        }

        if (enabledProp != null)
        {
            float oldLabelWidth = EditorGUIUtility.labelWidth;

            EditorGUIUtility.labelWidth = 40f;

            EditorGUI.PropertyField(
                enabledRect,
                enabledProp,
                new GUIContent("On"));

            EditorGUIUtility.labelWidth = oldLabelWidth;
        }

        EditorGUI.indentLevel = oldIndent;
        EditorGUI.indentLevel++;

        float y = rowRect.yMax;

        foreach (var fieldName in Extras(property))
        {
            var sp = property.FindPropertyRelative(fieldName);

            if (sp == null)
                continue;

            float fieldHeight = HeightFor(sp);

            y += Gap;

            EditorGUI.PropertyField(
                new Rect(
                    position.x,
                    y,
                    position.width,
                    fieldHeight),
                sp,
                true);

            y += fieldHeight;
        }

        y += Gap;

        Rect foldoutRect = new(
            position.x,
            y,
            position.width,
            line);

        string title =
            "Scales" +
            (ScalesModified(property)
                ? " (modified)"
                : "");

        if (TypeOf(property) ==
            InfectedEnums.InfectedTraitType.Modifier)
        {
            EditorGUI.LabelField(
                foldoutRect,
                title,
                EditorStyles.boldLabel);
        }
        else
        {
            property.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                property.isExpanded,
                title,
                true);
        }

        y += line;

        if (ScalesOpen(property))
        {
            EditorGUI.indentLevel++;

            foreach (var scale in Scales)
            {
                var sp = property.FindPropertyRelative(scale);

                if (sp == null)
                    continue;

                float fieldHeight = HeightFor(sp);

                y += Gap;

                EditorGUI.PropertyField(
                    new Rect(
                        position.x,
                        y,
                        position.width,
                        fieldHeight),
                    sp,
                    true);

                y += fieldHeight;
            }

            EditorGUI.indentLevel--;
        }

        EditorGUI.indentLevel--;
        EditorGUI.EndProperty();
    }
}