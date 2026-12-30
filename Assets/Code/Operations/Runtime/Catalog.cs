using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kocp.Operations
{
    public sealed class RuleRow
    {
        readonly Dictionary<string,string> values;
        public int Id { get; }
        internal RuleRow(int id, string[] pairs)
        {
            Id=id; values=new Dictionary<string,string>();
            for(int i=0;i<pairs.Length;i+=2) values.Add(pairs[i],pairs[i+1]);
        }
        public bool Has(string field) => values.ContainsKey(field);
        public string Text(string field, string fallback="") => values.TryGetValue(field,out var v)?v:fallback;
        public decimal Number(string field, decimal fallback=0) => Has(field)?decimal.Parse(values[field],CultureInfo.InvariantCulture):fallback;
        public int Int(string field, int fallback=0) => checked((int)Number(field,fallback));
        public int[] Ids(string field) => Has(field)?values[field].Split(',').Select(v=>int.Parse(v,CultureInfo.InvariantCulture)).ToArray():Array.Empty<int>();
    }
    public sealed class Catalog
    {
        readonly Dictionary<string,Dictionary<int,RuleRow>> tables=new Dictionary<string,Dictionary<int,RuleRow>>();
        bool frozen;
        internal void Add(string table,int id,string[] pairs)
        {
            if(frozen) throw new InvalidOperationException("Catalog is frozen.");
            if(!tables.TryGetValue(table,out var rows)) tables.Add(table,rows=new Dictionary<int,RuleRow>());
            rows.Add(id,new RuleRow(id,pairs));
        }
        internal Catalog Freeze() { frozen=true;return this; }
        public RuleRow Row(string table,int id) => tables[table][id];
        public IEnumerable<RuleRow> Rows(string table) => tables[table].Values.OrderBy(r=>r.Id);
    }
}
