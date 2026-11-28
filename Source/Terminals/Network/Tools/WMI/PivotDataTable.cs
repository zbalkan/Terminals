using System.Collections.Generic;
using System.Data;

namespace Terminals.Network.WMI
{
    internal class PivotDataTable
    {
        public static Dictionary<string, string> ConvertToNameValue(DataTable dataValues, int index)
        {
            Dictionary<string, string> nv = new Dictionary<string, string>();

            DataRow row = dataValues.Rows[index];
            //columns become the names
            foreach (DataColumn col in dataValues.Columns)
            {
                nv.Add(col.ColumnName, row[col].ToString());
            }

            return nv;
        }
    }
}
