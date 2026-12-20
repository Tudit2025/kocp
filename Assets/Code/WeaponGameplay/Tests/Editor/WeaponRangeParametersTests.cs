using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.IO.Compression;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kocp.WeaponGameplay.Tests
{
    public sealed class WeaponRangeParametersTests
    {
        string directory;
        WeaponDefinition[] sources;
        Dictionary<string, WeaponRangeParameters> values;
        string TablePath => Path.Combine(directory, WeaponRangeWorkbook.TableFileName);
        [SetUp] public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "KocpRangeTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            sources = new[] { "300ss", "bm4" }.Select(id => AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Game/Weapons/Definitions/WD_" + id + ".asset")).ToArray();
            values = sources.ToDictionary(s => s.id, WeaponRangeParameters.From);
            WeaponRangeWorkbook.WriteTable(TablePath, sources, tuning: values);
        }
        void Write(WeaponRangeParameters p) { values[p.id] = p; WeaponRangeWorkbook.WriteTable(TablePath, sources, tuning: values); }
        [TearDown] public void TearDown() { Directory.Delete(directory, true); }
        [Test] public void ReloadChangesActualShotAndAmmoWithoutChangingSourceAssets()
        {
            float originalDamage = sources[0].damage;
            var p = WeaponRangeParameters.From(sources[0]);
            p.damage = 123; p.capacity = 7; p.initialReserve = 13; p.secondsPerShot = .5f;
            p.bloomPerShotDegrees = 1; p.manualCycle = false; Write(p);
            var loaded = WeaponRangeParameters.LoadDirectory(directory, sources);
            try
            {
                var state = new WeaponState(loaded[0]);
                Assert.That(state.Rounds, Is.EqualTo(7)); Assert.That(state.Reserve, Is.EqualTo(13));
                Assert.That(state.TryFire(0, true), Is.True); Assert.That(state.TryFire(.49f, true), Is.False);
                Assert.That(state.TryFire(.5f, true), Is.True);
                Assert.That(loaded[0].damage, Is.EqualTo(123)); Assert.That(sources[0].damage, Is.EqualTo(originalDamage));
            }
            finally { foreach (var w in loaded) WeaponRangeParameters.Release(w); }
        }
        [Test] public void InvalidSecondFileCannotMutateFirstSource()
        {
            float damage = sources[0].damage;
            var first = WeaponRangeParameters.From(sources[0]); first.damage = 999; Write(first);
            var second = WeaponRangeParameters.From(sources[1]); second.capacity = 0; Write(second);
            Assert.Throws<InvalidOperationException>(() => WeaponRangeParameters.LoadDirectory(directory, sources));
            Assert.That(sources[0].damage, Is.EqualTo(damage));
        }
        [Test] public void MissingFileAndMismatchedIdentityAreRejected()
        {
            EditCell("A3", "wrong");
            Assert.Throws<InvalidOperationException>(() => WeaponRangeParameters.LoadDirectory(directory, sources));
            File.Delete(TablePath);
            Assert.Throws<InvalidOperationException>(() => WeaponRangeParameters.LoadDirectory(directory, sources));
        }
        [TestCase("{\"damage\":1}")]
        [TestCase("{\"damage\":1,\"damage\":2}")]
        [TestCase("{\"unknown\":2}")]
        [TestCase("{\"capacity\":1.5}")]
        [TestCase("{\"damage\":1e999}")]
        [TestCase("{\"manualCycle\":1}")]
        [TestCase("{\"damage\":1,}")]
        public void InvalidDocumentsAreRejected(string json) => Assert.Throws<FormatException>(() => WeaponRangeParameters.Parse(json));
        [Test] public void LegacyFilesDefaultToOneAndInvalidMultipliersAreRejected()
        {
            var p = WeaponRangeParameters.From(sources[0]);
            string json = JsonUtility.ToJson(p);
            string legacy = System.Text.RegularExpressions.Regex.Replace(json, "\"viewDistanceMultiplier\":1(?:\\.0)?,", "");
            Assert.That(WeaponRangeParameters.Parse(legacy).viewDistanceMultiplier, Is.EqualTo(1));
            foreach (float invalid in new[] { 0, .5f, 11, float.NaN, float.PositiveInfinity })
            {
                var clone = UnityEngine.Object.Instantiate(sources[0]);
                try { p.viewDistanceMultiplier = invalid; Assert.Throws<InvalidOperationException>(() => p.Apply(clone)); }
                finally { WeaponRangeParameters.Release(clone); }
            }
            p.viewDistanceMultiplier = 2; Write(p);
            var loaded = WeaponRangeParameters.LoadDirectory(directory, sources);
            try { Assert.That(loaded[0].viewDistanceMultiplier, Is.EqualTo(2)); }
            finally { foreach (var w in loaded) WeaponRangeParameters.Release(w); }
        }
        void EditCell(string address, string value, bool formula = false)
        {
            using (var zip = ZipFile.Open(TablePath, ZipArchiveMode.Update))
            {
                XDocument xml;
                var entry = zip.GetEntry("xl/worksheets/sheet1.xml");
                using (var stream = entry.Open()) xml = XDocument.Load(stream);
                XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                var cell = xml.Descendants(s + "c").Single(c => (string)c.Attribute("r") == address);
                cell.RemoveNodes(); cell.SetAttributeValue("t", "inlineStr");
                cell.Add(new XElement(s + "is", new XElement(s + "t", value)));
                if (formula) cell.Add(new XElement(s + "f", "1+1"));
                entry.Delete();
                using (var stream = zip.CreateEntry("xl/worksheets/sheet1.xml").Open()) xml.Save(stream);
            }
        }
        [TestCase("A4", "300ss")]
        [TestCase("D3", "NaN")]
        [TestCase("J3", "7.5")]
        [TestCase("C1", "string")]
        [TestCase("C2", "wrong")]
        [TestCase("A3", "")]
        public void InvalidTableCellsAreRejected(string cell, string value)
        {
            EditCell(cell, value);
            Assert.Throws<InvalidOperationException>(() => WeaponRangeParameters.LoadDirectory(directory, sources));
        }
        [Test] public void FormulasRejectedButReferenceEditsIgnored()
        {
            EditCell("AD3", "designer annotation", true);
            var loaded = WeaponRangeParameters.LoadDirectory(directory, sources);
            foreach (var w in loaded) WeaponRangeParameters.Release(w);
            EditCell("D3", "2", true);
            Assert.Throws<InvalidOperationException>(() => WeaponRangeParameters.LoadDirectory(directory, sources));
        }
        [Test] public void LegacyMigrationPreservesValuesAndDoesNotOverwriteTable()
        {
            File.Delete(TablePath);
            var p = WeaponRangeParameters.From(sources[0]); p.damage = 143;
            WeaponRangeWorkbook.Write(Path.Combine(directory, p.id + ".xlsx"), p);
            WeaponRangeWorkbook.SeedTable(directory, sources, null);
            Assert.That(WeaponRangeWorkbook.ReadTable(TablePath, sources.Select(s => s.id))[p.id].damage, Is.EqualTo(143));
            var bytes = File.ReadAllBytes(TablePath);
            WeaponRangeWorkbook.SeedTable(directory, sources, null);
            Assert.That(File.ReadAllBytes(TablePath), Is.EqualTo(bytes));
        }
        [Test] public void EveryCatalogAssetRoundTripsAll27Parameters()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponGameCatalog>("Assets/Game/Weapons/WeaponCatalog.asset");
            Assert.That(typeof(WeaponRangeParameters).GetFields().Length, Is.EqualTo(29));
            WeaponRangeWorkbook.WriteTable(TablePath, catalog.weapons);
            var table = WeaponRangeWorkbook.ReadTable(TablePath, catalog.weapons.Select(w => w.id));
            Assert.That(table.Count, Is.EqualTo(catalog.weapons.Length));
            foreach (var source in catalog.weapons)
            {
                var p = WeaponRangeParameters.From(source);
                var copy = UnityEngine.Object.Instantiate(source);
                try { table[source.id].Apply(copy); Assert.That(JsonUtility.ToJson(WeaponRangeParameters.From(copy)), Is.EqualTo(JsonUtility.ToJson(p))); }
                finally { WeaponRangeParameters.Release(copy); }
            }
        }
    }
}
