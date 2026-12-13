#if UNITY_EDITOR
using MalbersAnimations;
using UnityEditor;

namespace ParadiZe.Combat.EditorTools
{
    /// <summary>Keeps the normal Malbers Weapon Manager inspector and adds the v6 fields under it.</summary>
    [CustomEditor(typeof(V6WeaponManager))]
    public class V6WeaponManagerEditor : MWeaponManagerEditor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            serializedObject.Update();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("AC Human v6 ranged", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.v6Bridge)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.hideArmPoseForV6)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.defaultEquipDelay)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.defaultHolsterDelay)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.secondPressHolsters)), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.OnOffhandDrawRequest)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(V6WeaponManager.OnFireModeChanged)));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
