using System;
using UnityEngine;

namespace Kocp.Appearance
{
    [CreateAssetMenu(menuName = "KOCP/Appearance/Body Profile")]
    public sealed class AppearanceBodyProfile : ScriptableObject
    {
        public string bodyId;
        public int revision = 1;
        public Mesh referenceBody;
        public string[] boneNames, regionNames;
        [Tooltip("Explicitly supported source body IDs for style/color migration. Geometry is never reused.")]
        public string[] migrateFromBodyIds = Array.Empty<string>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(bodyId) || revision < 1 || !referenceBody || boneNames == null ||
                boneNames.Length != referenceBody.bindposes.Length || regionNames == null || regionNames.Length < 2 || regionNames.Length > 30)
                throw new InvalidOperationException("Invalid appearance body profile.");
        }

        public void CheckMesh(Mesh mesh)
        {
            if (!mesh || !referenceBody) throw new InvalidOperationException("Missing appearance binding mesh.");
            var expected = referenceBody.bindposes; var actual = mesh.bindposes;
            if (actual.Length != expected.Length) throw new InvalidOperationException("Appearance bind pose count mismatch.");
            for (int i = 0; i < actual.Length; i++) for (int k = 0; k < 16; k++)
                if (float.IsNaN(actual[i][k]) || float.IsInfinity(actual[i][k]) || Mathf.Abs(actual[i][k] - expected[i][k]) > .00001f)
                    throw new InvalidOperationException("Appearance bind pose differs from " + bodyId + ": " + mesh.name);
        }
    }
}
