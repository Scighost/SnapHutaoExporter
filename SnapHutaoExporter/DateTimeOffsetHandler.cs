using Dapper;
using System.Data;

namespace SnapHutaoExporter;

public class DateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset>
{
    public override DateTimeOffset Parse(object value)
    {
        if (value is string str)
        {
            return DateTimeOffset.Parse(str);
        }
        else
        {
            return new DateTimeOffset();
        }
    }

    public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
    {
        parameter.Value = value.ToString();
    }
}