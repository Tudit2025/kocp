using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;

namespace Kocp.WeaponGameplay
{
    // Standard OOXML, no Excel process or native/third-party dependency in the player.
    public static partial class WeaponRangeWorkbook
    {
        static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        static readonly FieldInfo[] Fields = typeof(WeaponRangeParameters).GetFields(BindingFlags.Public | BindingFlags.Instance);
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string> {
            {"schemaVersion","格式版本（勿改）"},{"id","武器编号（勿改）"},{"viewDistanceMultiplier","视距倍率"},
            {"damage","单颗弹丸伤害"},{"secondsPerShot","射击间隔（秒）"},{"burstRecovery","点射恢复（秒）"},
            {"cycleSeconds","枪机循环（秒）"},{"range","射程尺度（米）"},{"penetration","穿甲等级"},
            {"capacity","弹匣容量"},{"initialReserve","初始备弹"},{"burstCount","点射发数"},{"pellets","每发弹丸数"},
            {"fireMode","射击模式"},{"manualCycle","手动枪机循环"},{"pelletSpacingDegrees","弹丸间距（度）"},
            {"suppressionEfficiency","压制效率"},{"impactImpulsePerDamage","每点伤害冲量"},
            {"aimedHalfAngleDegrees","瞄准散布半角（度）"},{"unaimedHalfAngleDegrees","非瞄准散布半角（度）"},
            {"maxHalfAngleDegrees","最大散布半角（度）"},{"bloomPerShotDegrees","每发散布增长（度）"},
            {"spreadRecoveryRate","散布恢复速率"},{"rotationAccuracyFreeSpeed","免惩罚转向速度（度/秒）"},
            {"rotationAccuracyMaxSpeed","最大惩罚转向速度（度/秒）"},{"rotationAccuracyMaxLoss","最大转向惩罚比例"},
            {"recoilPerShot","每发后坐力"},{"recoilRecovery","后坐恢复速度"},{"maximumRecoil","后坐力上限"}
        };
        public static string Describe(WeaponRangeParameters values) => string.Join("\n", Fields.Select(f => Labels[f.Name] + "：" + Convert.ToString(f.GetValue(values), CultureInfo.InvariantCulture)));
        static XDocument ReadXml(ZipArchive zip, string name)
        {
            var entry = zip.GetEntry(name) ?? throw new FormatException("缺少工作簿内容：" + name);
            if (entry.Length > 4 * 1024 * 1024) throw new FormatException("工作表过大：" + name);
            using (var stream = entry.Open())
            using (var xml = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4 * 1024 * 1024 }))
                return XDocument.Load(xml);
        }
        public static WeaponRangeParameters Read(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var book = ReadXml(zip, "xl/workbook.xml");
                var sheet = book.Descendants().SingleOrDefault(x => x.Name.LocalName == "sheet" && (string)x.Attribute("name") == "武器参数")
                    ?? throw new FormatException("找不到“武器参数”工作表。");
                string id = sheet.Attributes().Single(x => x.Name.LocalName == "id").Value;
                var rel = ReadXml(zip, "xl/_rels/workbook.xml.rels").Descendants().Single(x => x.Name.LocalName == "Relationship" && (string)x.Attribute("Id") == id);
                if ((string)rel.Attribute("TargetMode") == "External") throw new FormatException("不支持外部工作表。");
                string target = new Uri(new Uri("http://workbook/xl/workbook.xml"), (string)rel.Attribute("Target")).AbsolutePath.TrimStart('/');
                string[] strings = zip.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() : ReadXml(zip, "xl/sharedStrings.xml").Descendants().Where(x => x.Name.LocalName == "si").Select(x => string.Concat(x.Descendants().Where(t => t.Name.LocalName == "t").Select(t => t.Value))).ToArray();
                var result = new WeaponRangeParameters();
                var seen = new HashSet<string>();
                foreach (var row in ReadXml(zip, target).Descendants().Where(x => x.Name.LocalName == "row"))
                {
                    if ((string)row.Attribute("r") == "1") continue;
                    var cells = row.Elements().Where(x => x.Name.LocalName == "c").ToArray();
                    var keyCell = cells.SingleOrDefault(x => Column(x) == "A");
                    var valueCell = cells.SingleOrDefault(x => Column(x) == "C");
                    string key = Cell(keyCell, strings).Trim();
                    if (key.Length == 0)
                    {
                        if (!string.IsNullOrWhiteSpace(Cell(valueCell, strings))) throw new FormatException("A" + (string)row.Attribute("r") + " 缺少字段名。");
                        continue;
                    }
                    var field = Fields.SingleOrDefault(f => f.Name == key);
                    if (field == null || !seen.Add(key)) throw new FormatException("未知或重复字段：" + key);
                    string value = Cell(valueCell, strings).Trim();
                    try
                    {
                        object parsed;
                        if (field.FieldType == typeof(string)) parsed = value;
                        else if (field.FieldType == typeof(bool)) parsed = value == "1" || value == "是" || value.Equals("true", StringComparison.OrdinalIgnoreCase) ? true : value == "0" || value == "否" || value.Equals("false", StringComparison.OrdinalIgnoreCase) ? false : throw new FormatException();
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
                        field.SetValue(result, parsed);
                    }
                    catch (Exception error) { throw new FormatException($"C{(string)row.Attribute("r")}（{key}）数值无效：{value}", error); }
                }
                var missing = Fields.Where(f => !seen.Contains(f.Name)).Select(f => f.Name).ToArray();
                if (missing.Length != 0) throw new FormatException("缺少参数行：" + string.Join(", ", missing));
                return result;
            }
        }
        static string Column(XElement c) => new string(((string)c.Attribute("r") ?? "").TakeWhile(char.IsLetter).ToArray());
        static string Cell(XElement cell, string[] strings)
        {
            if (cell == null) return "";
            if (cell.Elements().Any(x => x.Name.LocalName == "f")) throw new FormatException((string)cell.Attribute("r") + " 不支持公式，请填入数值。");
            string type = (string)cell.Attribute("t");
            string value = cell.Elements().FirstOrDefault(x => x.Name.LocalName == "v")?.Value ?? "";
            if (type == "s") return strings[int.Parse(value, CultureInfo.InvariantCulture)];
            if (type == "inlineStr") return string.Concat(cell.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value));
            if (type == "e") throw new FormatException((string)cell.Attribute("r") + " 含Excel错误值：" + value);
            return value;
        }
        static XElement TextCell(string address, string text, int style = 0) => new XElement(S + "c", new XAttribute("r", address), new XAttribute("t", "inlineStr"), new XAttribute("s", style), new XElement(S + "is", new XElement(S + "t", text)));
        static void Entry(ZipArchive zip, string name, string xml)
        { using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new System.Text.UTF8Encoding(false))) writer.Write(xml); }
        public static void Write(string path, WeaponRangeParameters values)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = File.Create(temporary))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    Entry(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
                    Entry(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Entry(zip, "xl/workbook.xml", "<workbook xmlns=\"" + S + "\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"武器参数\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                    Entry(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                    Entry(zip, "xl/styles.xml", "<styleSheet xmlns=\"" + S + "\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Microsoft YaHei\"/></font><font><b/><sz val=\"11\"/><name val=\"Microsoft YaHei\"/></font></fonts><fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFF2CC\"/><bgColor indexed=\"64\"/></patternFill></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"3\"><xf xfId=\"0\"/><xf fontId=\"1\" xfId=\"0\" applyFont=\"1\"/><xf fillId=\"2\" xfId=\"0\" applyFill=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
                    var data = new XElement(S + "sheetData", new XElement(S + "row", new XAttribute("r", 1), TextCell("A1", "字段（勿改）", 1), TextCell("B1", "参数名称", 1), TextCell("C1", "数值（修改此列）", 1), TextCell("D1", "说明", 1)));
                    int row = 2;
                    foreach (var field in Fields)
                    {
                        object value = field.GetValue(values);
                        string text = value is float number ? number.ToString("R", CultureInfo.InvariantCulture) : field.FieldType.IsEnum ? Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);
                        var cell = field.FieldType == typeof(string) || field.FieldType == typeof(bool) ? TextCell("C" + row, text, 2) : new XElement(S + "c", new XAttribute("r", "C" + row), new XAttribute("s", 2), new XElement(S + "v", text));
                        string note = field.Name == "fireMode" ? "0=半自动；1=自动；2=点射" : field.Name == "manualCycle" ? "TRUE/FALSE，亦可填 是/否" : field.Name == "viewDistanceMultiplier" ? "1～10；仅右键瞄准生效，1倍不偏移镜头" : "仅填常量；完整范围见使用说明";
                        data.Add(new XElement(S + "row", new XAttribute("r", row), TextCell("A" + row, field.Name), TextCell("B" + row, Labels[field.Name]), cell, TextCell("D" + row, note)));
                        row++;
                    }
                    var sheet = new XElement(S + "worksheet", new XElement(S + "sheetViews", new XElement(S + "sheetView", new XAttribute("workbookViewId", 0), new XElement(S + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"), new XAttribute("state", "frozen")))), new XElement(S + "cols", new XElement(S + "col", new XAttribute("min", 1), new XAttribute("max", 1), new XAttribute("width", 34), new XAttribute("customWidth", 1)), new XElement(S + "col", new XAttribute("min", 2), new XAttribute("max", 2), new XAttribute("width", 32), new XAttribute("customWidth", 1)), new XElement(S + "col", new XAttribute("min", 3), new XAttribute("max", 3), new XAttribute("width", 23), new XAttribute("customWidth", 1)), new XElement(S + "col", new XAttribute("min", 4), new XAttribute("max", 4), new XAttribute("width", 55), new XAttribute("customWidth", 1))), data);
                    Entry(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
                }
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
