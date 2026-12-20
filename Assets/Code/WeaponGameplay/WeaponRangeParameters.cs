using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Flat, versioned designer contract. No resource references or legacy migration fields.
    [Serializable]
    public sealed class WeaponRangeParameters
    {
        public int schemaVersion = 1;
        public string id;
        public float viewDistanceMultiplier = 1;
        public float damage, secondsPerShot, burstRecovery, cycleSeconds, range;
        public int penetration, capacity, initialReserve, burstCount, pellets;
        public WeaponFireMode fireMode;
        public bool manualCycle;
        public float pelletSpacingDegrees, suppressionEfficiency, impactImpulsePerDamage;
        public float aimedHalfAngleDegrees, unaimedHalfAngleDegrees, maxHalfAngleDegrees;
        public float bloomPerShotDegrees, spreadRecoveryRate;
        public float rotationAccuracyFreeSpeed, rotationAccuracyMaxSpeed, rotationAccuracyMaxLoss;
        public float recoilPerShot, recoilRecovery, maximumRecoil;

        static readonly FieldInfo[] Fields = typeof(WeaponRangeParameters).GetFields(BindingFlags.Instance | BindingFlags.Public);
        public static WeaponRangeParameters From(WeaponDefinition weapon)
        {
            var result = new WeaponRangeParameters();
            foreach (var field in Fields)
                if (field.Name != nameof(schemaVersion)) field.SetValue(result, typeof(WeaponDefinition).GetField(field.Name).GetValue(weapon));
            return result;
        }
        public void Apply(WeaponDefinition weapon)
        {
            if (schemaVersion != 1 || id != weapon.id) throw new FormatException("schemaVersion must be 1 and id must match the filename/weapon.");
            foreach (var field in Fields)
                if (field.Name != nameof(schemaVersion) && field.Name != nameof(id))
                    typeof(WeaponDefinition).GetField(field.Name).SetValue(weapon, field.GetValue(this));
            weapon.Validate();
        }

        // Require every field exactly once; reject typos, duplicate keys and invalid types instead of silently defaulting.
        public static WeaponRangeParameters Parse(string json)
        {
            var result = new WeaponRangeParameters();
            var remaining = new HashSet<string>();
            foreach (var f in Fields) remaining.Add(f.Name);
            remaining.Remove(nameof(viewDistanceMultiplier)); // Optional in pre-multiplier files.
            string body = json.Trim();
            if (!body.StartsWith("{") || !body.EndsWith("}")) throw new FormatException("Expected a JSON object.");
            body = body.Substring(1, body.Length - 2);
            var pattern = new Regex("\\G\\s*\"(?<key>[A-Za-z][A-Za-z0-9]*)\"\\s*:\\s*(?<value>\"[^\"\\\\]*\"|true|false|-?(?:0|[1-9][0-9]*)(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)\\s*(?<end>,|$)");
            int position = 0;
            bool seenMultiplier = false;
            while (position < body.Length)
            {
                var match = pattern.Match(body, position);
                if (!match.Success) throw new FormatException("Invalid JSON near character " + position);
                string key = match.Groups["key"].Value, token = match.Groups["value"].Value;
                if (key == nameof(viewDistanceMultiplier))
                {
                    if (seenMultiplier) throw new FormatException("Duplicate field: " + key);
                    seenMultiplier = true;
                }
                else if (!remaining.Remove(key)) throw new FormatException("Unknown or duplicate field: " + key);
                var field = typeof(WeaponRangeParameters).GetField(key);
                try
                {
                    object value;
                    if (field.FieldType == typeof(string))
                    {
                        if (!token.StartsWith("\"")) throw new FormatException();
                        value = token.Substring(1, token.Length - 2);
                    }
                    else if (field.FieldType == typeof(bool)) value = bool.Parse(token);
                    else if (field.FieldType == typeof(float))
                    {
                        float number = float.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
                        if (!float.IsFinite(number)) throw new FormatException();
                        value = number;
                    }
                    else if (field.FieldType.IsEnum) value = Enum.ToObject(field.FieldType, int.Parse(token, CultureInfo.InvariantCulture));
                    else value = int.Parse(token, CultureInfo.InvariantCulture);
                    field.SetValue(result, value);
                }
                catch (Exception error) { throw new FormatException("Invalid value for " + key + ": " + token, error); }
                position = match.Index + match.Length;
                if (match.Groups["end"].Value == "," && string.IsNullOrWhiteSpace(body.Substring(position)))
                    throw new FormatException("Trailing comma.");
            }
            if (remaining.Count > 0) throw new FormatException("Missing fields: " + string.Join(", ", remaining));
            return result;
        }

        public static WeaponDefinition[] LoadDirectory(string directory, WeaponDefinition[] sources)
        {
            var staged = new List<WeaponDefinition>();
            string filename = directory;
            try
            {
                filename = Path.Combine(directory, WeaponRangeWorkbook.TableFileName);
                var table = WeaponRangeWorkbook.ReadTable(filename, sources.Select(s => s.id));
                foreach (var source in sources)
                {
                    var parameters = table[source.id];
                    var clone = UnityEngine.Object.Instantiate(source);
                    staged.Add(clone);
                    parameters.Apply(clone);
                }
                return staged.ToArray();
            }
            catch (Exception error)
            {
                foreach (var clone in staged) Release(clone);
                throw new InvalidOperationException(Path.GetFileName(filename) + ": " + error.Message, error);
            }
        }
        public static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
