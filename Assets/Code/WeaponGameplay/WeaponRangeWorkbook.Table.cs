using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace Kocp.WeaponGameplay
{
    [Serializable]
    public sealed class WeaponRangeReference
    {
        public string id;
        public string[] values;
    }

    public static partial class WeaponRangeWorkbook
    {
        public const string TableFileName = "Weapons.xlsx";
        public static readonly string[] ReferenceLabels = {
            "武器槽位 [slot]", "发射类型 [delivery]", "武器定义资源 [definition]", "模型预制体 [visualPrefab]",
            "网格资源及节点 [meshes]", "材质资源 [materials]", "HUD 图标 [hudIcon]", "程序化动画配置 [animationProfile]",
            "瞄准轴参考点 [AimFrame]", "枪口参考点 [Muzzle]", "主手握点 [PrimaryGrip]", "辅助手握点 [SupportGrip]", "枪托接触点 [StockContact]",
            "抛壳参考点 [EjectionPort]", "弹匣插槽 [MagazineSocket]", "弹匣握点 [MagazineGrip]", "弹匣节点 [Magazine]",
            "装填口 [LoadingPort]", "供弹盘 [FeedTray]", "操作柄参考点 [ActionHandles]", "活动部件 [movingParts]",
            "弹匣退出轴 [magazineWithdrawalAxis]", "弹匣退出距离（米） [magazineWithdrawalDistance]", "是否抛壳 [EjectsCasings]",
            "供弹方式 [feedStyle]", "参考长度（米） [referenceLength]", "瞄准姿态参数 [AimPose]", "冲刺姿态参数 [SprintPose]", "换弹姿态参数 [ReloadPose]",
            "瞄准躯干偏航（度） [aimingTorsoYaw]", "主手弯曲 [primaryHandCurl]", "辅助手弯曲 [supportHandCurl]",
            "视觉后坐参数 [visualRecoil]", "换弹阶段与事件 [reloadStages]", "装填物来源 [freshAmmunitionSource]",
            "枪声配置 [shotAudio]", "枪声片段 [shots]", "输出混音组 [output]", "音高 [shotPitch]", "武器增益（dB） [shotGainDb]",
            "音频库增益（dB） [audioGainDb]", "近距离（米） [audioMinDistance]", "远距离（米） [audioMaxDistance]", "音高随机量 [pitchVariation]",
            "弹体配置 [projectileProfile]", "弹体发射设置 [projectileLaunch]", "弹体速度（米/秒） [projectileSpeed]", "爆炸半径（米） [blastRadius]"
        };
        static readonly FieldInfo[] TuningFields = typeof(WeaponRangeParameters).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.Name != "schemaVersion" && f.Name != "id").ToArray();
        public static int TuningColumnCount => 2 + TuningFields.Length;
        static string TypeName(FieldInfo f) => f.FieldType == typeof(float) ? "float" : f.FieldType == typeof(bool) ? "bool" : "int";
        static string Header(FieldInfo f) => Labels[f.Name] + " [" + f.Name + "]" + (f.Name == "fireMode" ? "（0半自动/1自动/2点射）" : "");
        static string ReferenceType(int index)
        {
            if (index == 23) return "bool";
            return new[] { 22, 25, 29, 30, 31, 38, 39, 40, 41, 42, 43, 46, 47 }.Contains(index) ? "float" : "string";
        }
        static string Address(int column, int row)
        {
            string name = "";
            for (int n = column + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
            return name + row;
        }

        public static Dictionary<string, WeaponRangeParameters> ReadTable(string path, IEnumerable<string> expectedIds)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var sheet = ReadXml(zip, "xl/workbook.xml").Descendants(S + "sheet").Single(x => (string)x.Attribute("name") == "武器参数");
                string relationship = sheet.Attributes().Single(x => x.Name.LocalName == "id").Value;
                var rel = ReadXml(zip, "xl/_rels/workbook.xml.rels").Descendants().Single(x => x.Name.LocalName == "Relationship" && (string)x.Attribute("Id") == relationship);
                if ((string)rel.Attribute("TargetMode") == "External") throw new FormatException("不支持外部工作表。");
                string target = new Uri(new Uri("http://workbook/xl/workbook.xml"), (string)rel.Attribute("Target")).AbsolutePath.TrimStart('/');
                string[] strings = zip.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() : ReadXml(zip, "xl/sharedStrings.xml").Descendants(S + "si").Select(x => string.Concat(x.Descendants(S + "t").Select(t => t.Value))).ToArray();
                var cells = ReadXml(zip, target).Descendants(S + "c").ToDictionary(c => (string)c.Attribute("r"));
                string Value(int col, int row) => Cell(cells.TryGetValue(Address(col, row), out var cell) ? cell : null, strings).Trim();
                for (int c = 0; c < TuningColumnCount; c++)
                {
                    string type = c < 2 ? "string" : TypeName(TuningFields[c - 2]);
                    string label = c == 0 ? "武器编号 [id]" : c == 1 ? "名称 [displayName]（只读）" : Header(TuningFields[c - 2]);
                    if (Value(c, 1) != type || Value(c, 2) != label) throw new FormatException(Address(c, 1) + "/" + Address(c, 2) + " 表头不匹配，请保留两行表头及列顺序。");
                }
                var expected = new HashSet<string>(expectedIds, StringComparer.Ordinal);
                var result = new Dictionary<string, WeaponRangeParameters>(StringComparer.Ordinal);
                var rows = cells.Keys.Select(a => int.Parse(new string(a.SkipWhile(char.IsLetter).ToArray()), CultureInfo.InvariantCulture)).Where(r => r >= 3).Distinct().OrderBy(r => r);
                foreach (int row in rows)
                {
                    string id = Value(0, row);
                    if (id.Length == 0 && Enumerable.Range(0, TuningColumnCount).All(c => Value(c, row).Length == 0)) continue;
                    if (!expected.Contains(id) || result.ContainsKey(id)) throw new FormatException("A" + row + " 未知、空白或重复武器编号：" + id);
                    var values = new WeaponRangeParameters { id = id };
                    for (int c = 2; c < TuningColumnCount; c++)
                    {
                        var field = TuningFields[c - 2];
                        string value = Value(c, row);
                        try
                        {
                            object parsed;
                            if (field.FieldType == typeof(bool)) parsed = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) ? true : value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase) ? false : throw new FormatException();
                            else if (field.FieldType == typeof(float))
                            {
                                float number = float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
                                if (!float.IsFinite(number)) throw new FormatException();
                                parsed = number;
                            }
                            else
                            {
                                decimal number = decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
                                if (number != decimal.Truncate(number)) throw new FormatException();
                                int integer = checked((int)number);
                                parsed = field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, integer) : (object)integer;
                            }
                            field.SetValue(values, parsed);
                        }
                        catch (Exception error) { throw new FormatException(Address(c, row) + " " + field.Name + " 数值无效：" + value, error); }
                    }
                    result.Add(id, values);
                }
                var missing = expected.Except(result.Keys).ToArray();
                if (missing.Length != 0) throw new FormatException("缺少武器行：" + string.Join(", ", missing));
                return result;
            }
        }

        public static void WriteTable(string path, WeaponDefinition[] weapons, WeaponRangeReference[] references = null, IDictionary<string, WeaponRangeParameters> tuning = null)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Write(temporary, WeaponRangeParameters.From(weapons[0]));
                using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Update))
                {
                    zip.GetEntry("xl/worksheets/sheet1.xml").Delete();
                    zip.GetEntry("xl/styles.xml").Delete();
                    Entry(zip, "xl/styles.xml", "<styleSheet xmlns=\"" + S + "\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Microsoft YaHei\"/></font><font><b/><color rgb=\"FFFFFFFF\"/><sz val=\"11\"/><name val=\"Microsoft YaHei\"/></font></fonts><fills count=\"6\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF203864\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFF2CC\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFF2F2F2\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDDEBF7\"/></patternFill></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"5\"><xf xfId=\"0\"/><xf fontId=\"1\" fillId=\"2\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment wrapText=\"1\" vertical=\"center\"/></xf><xf fillId=\"3\" xfId=\"0\" applyFill=\"1\" applyAlignment=\"1\"><alignment vertical=\"top\"/></xf><xf fillId=\"4\" xfId=\"0\" applyFill=\"1\" applyAlignment=\"1\"><alignment vertical=\"top\" wrapText=\"1\"/></xf><xf fillId=\"5\" xfId=\"0\" applyFill=\"1\" applyAlignment=\"1\"><alignment vertical=\"top\" wrapText=\"1\"/></xf></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
                    var types = new XElement(S + "row", new XAttribute("r", 1), new XAttribute("ht", 22), new XAttribute("customHeight", 1));
                    var labels = new XElement(S + "row", new XAttribute("r", 2), new XAttribute("ht", 64), new XAttribute("customHeight", 1));
                    int columns = TuningColumnCount + ReferenceLabels.Length;
                    for (int c = 0; c < columns; c++)
                    {
                        types.Add(TextCell(Address(c, 1), c < 2 ? "string" : c >= TuningColumnCount ? ReferenceType(c - TuningColumnCount) : TypeName(TuningFields[c - 2]), 1));
                        labels.Add(TextCell(Address(c, 2), c == 0 ? "武器编号 [id]" : c == 1 ? "名称 [displayName]（只读）" : c < TuningColumnCount ? Header(TuningFields[c - 2]) : ReferenceLabels[c - TuningColumnCount] + "（只读）", 1));
                    }
                    var data = new XElement(S + "sheetData", types, labels);
                    for (int i = 0; i < weapons.Length; i++)
                    {
                        var weapon = weapons[i];
                        var values = tuning != null && tuning.TryGetValue(weapon.id, out var tuned) ? tuned : WeaponRangeParameters.From(weapon);
                        int r = i + 3;
                        var row = new XElement(S + "row", new XAttribute("r", r), new XAttribute("ht", 66), new XAttribute("customHeight", 1), TextCell(Address(0, r), weapon.id, 4), TextCell(Address(1, r), weapon.displayName, 4));
                        for (int c = 2; c < TuningColumnCount; c++)
                        {
                            var field = TuningFields[c - 2]; object value = field.GetValue(values);
                            string text = value is float number ? number.ToString("R", CultureInfo.InvariantCulture) : field.FieldType.IsEnum ? Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);
                            row.Add(field.FieldType == typeof(bool) ? TextCell(Address(c, r), text, 2) : new XElement(S + "c", new XAttribute("r", Address(c, r)), new XAttribute("s", 2), new XElement(S + "v", text)));
                        }
                        var reference = references?.SingleOrDefault(x => x.id == weapon.id);
                        for (int c = 0; c < ReferenceLabels.Length; c++) row.Add(TextCell(Address(TuningColumnCount + c, r), reference?.values != null && c < reference.values.Length ? reference.values[c] : "", 3));
                        data.Add(row);
                    }
                    var sheet = new XElement(S + "worksheet", new XElement(S + "sheetViews", new XElement(S + "sheetView", new XAttribute("workbookViewId", 0), new XElement(S + "pane", new XAttribute("xSplit", 2), new XAttribute("ySplit", 2), new XAttribute("topLeftCell", "C3"), new XAttribute("activePane", "bottomRight"), new XAttribute("state", "frozen")))), new XElement(S + "cols", new XElement(S + "col", new XAttribute("min", 1), new XAttribute("max", columns), new XAttribute("width", 28), new XAttribute("customWidth", 1))), data, new XElement(S + "autoFilter", new XAttribute("ref", "A2:" + Address(columns - 1, weapons.Length + 2))));
                    Entry(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
                }
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        // Only seed a missing unified table; never overwrite designer changes. Legacy files remain intact.
        public static void SeedTable(string directory, WeaponDefinition[] weapons, WeaponRangeReference[] references)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, TableFileName);
            if (File.Exists(path)) return;
            var tuning = new Dictionary<string, WeaponRangeParameters>();
            foreach (var weapon in weapons)
            {
                string legacy = Path.Combine(directory, weapon.id + ".xlsx");
                var values = File.Exists(legacy) ? Read(legacy) : WeaponRangeParameters.From(weapon);
                var clone = UnityEngine.Object.Instantiate(weapon);
                try { values.Apply(clone); } finally { WeaponRangeParameters.Release(clone); }
                tuning.Add(weapon.id, values);
            }
            WriteTable(path, weapons, references, tuning);
        }
    }
}
