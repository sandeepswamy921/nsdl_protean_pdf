using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;


namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class BulkImportSchemaHelper
    {
        private static SqlCommand CreateCommand(SqlConnection cn, SqlTransaction tx)
        {
            var cmd = cn.CreateCommand();
            if (tx != null)
                cmd.Transaction = tx;
            return cmd;
        }

        public static void EnsureStageSchema(SqlConnection cn, string stageTable, string destTable, SqlTransaction tx = null)
        {
            if (!TableExists(cn, stageTable, tx))
                return;

            var stageCols = LoadColumns(cn, stageTable, tx);
            var destCols = LoadColumns(cn, destTable, tx);

            string quotedStage = QuoteTable(stageTable);

            foreach (var stage in stageCols.Values)
            {
                if (destCols.TryGetValue(stage.Name, out var dest))
                {
                    if (IsTextType(stage.TypeName) && IsTextType(dest.TypeName))
                    {
                        int stageLen = GetCharLength(stage.TypeName, stage.MaxLength);
                        int destLen = GetCharLength(dest.TypeName, dest.MaxLength);
                        bool widen = (destLen == -1 && stageLen != -1) ||
                                     (destLen != -1 && stageLen != -1 && destLen > stageLen);

                        if (widen)
                        {
                            string typeSql = BuildTextTypeSql(dest.TypeName, destLen);
                            ExecuteAlter(cn, quotedStage, stage.Name, typeSql, stage.IsNullable, tx);
                        }
                    }
                    else if (IsDecimalType(stage.TypeName) && IsDecimalType(dest.TypeName))
                    {
                        bool widen = dest.Precision > stage.Precision || dest.Scale > stage.Scale;
                        if (widen)
                        {
                            string typeSql = $"{dest.TypeName}({dest.Precision},{dest.Scale})";
                            ExecuteAlter(cn, quotedStage, stage.Name, typeSql, stage.IsNullable, tx);
                        }
                    }
                }
                else
                {
                    if (IsTextType(stage.TypeName))
                    {
                        int stageLen = GetCharLength(stage.TypeName, stage.MaxLength);
                        if (stageLen != -1)
                        {
                            string typeSql = BuildTextTypeSql(
                                IsUnicodeType(stage.TypeName) ? "nvarchar" : "varchar",
                                -1);
                            ExecuteAlter(cn, quotedStage, stage.Name, typeSql, stage.IsNullable, tx);
                        }
                    }
                }
            }
        }

        public static void EnsureTextColumnMinWidth(SqlConnection cn, string tableName, string columnName, int minLength, SqlTransaction tx = null)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
DECLARE @tableName sysname = @t;
DECLARE @columnName sysname = @c;
DECLARE @minLen int = @m;

IF OBJECT_ID(@tableName, 'U') IS NULL
    RETURN;

DECLARE @type sysname;
DECLARE @len int;
DECLARE @nullable bit;

SELECT
    @type = ty.name,
    @len = c.max_length,
    @nullable = c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@tableName)
  AND c.name = @columnName;

IF @type IS NOT NULL AND @type IN ('varchar', 'nvarchar', 'char', 'nchar')
BEGIN
    DECLARE @lenChars int = CASE
        WHEN @len = -1 THEN -1
        WHEN @type IN ('nvarchar', 'nchar') THEN @len / 2
        ELSE @len
    END;

    IF @lenChars IS NOT NULL AND @lenChars <> -1 AND @lenChars < @minLen
    BEGIN
        DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName +
            N' ALTER COLUMN [' + @columnName + N'] ' + @type + N'(' + CAST(@minLen AS nvarchar(10)) + N') ' +
            CASE WHEN @nullable = 1 THEN N'NULL' ELSE N'NOT NULL' END;
        EXEC (@sql);
    END
END";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@t", tableName);
            cmd.Parameters.AddWithValue("@c", columnName);
            cmd.Parameters.AddWithValue("@m", minLength);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureTextColumnMax(SqlConnection cn, string tableName, string columnName, SqlTransaction tx = null)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF OBJECT_ID(@tableName, 'U') IS NULL
    RETURN;

DECLARE @type sysname;
DECLARE @len int;
DECLARE @nullable bit;

SELECT
    @type = ty.name,
    @len = c.max_length,
    @nullable = c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@tableName)
  AND c.name = @columnName;

IF @type IS NOT NULL AND @type IN ('varchar', 'nvarchar', 'char', 'nchar')
BEGIN
    IF @len IS NULL OR @len <> -1
    BEGIN
        DECLARE @targetType sysname =
            CASE WHEN @type IN ('nvarchar', 'nchar') THEN 'nvarchar' ELSE 'varchar' END;
        DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName +
            N' ALTER COLUMN [' + @columnName + N'] ' + @targetType + N'(MAX) ' +
            CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
        EXEC (@sql);
    END
END";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@tableName", tableName);
            cmd.Parameters.AddWithValue("@columnName", columnName);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureDecimalColumnMinPrecisionScale(SqlConnection cn, string tableName, string columnName, int minPrecision, int minScale, SqlTransaction tx = null)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF OBJECT_ID(@tableName, 'U') IS NULL
    RETURN;

DECLARE @type sysname;
DECLARE @prec int;
DECLARE @scale int;
DECLARE @nullable bit;

SELECT
    @type = ty.name,
    @prec = c.precision,
    @scale = c.scale,
    @nullable = c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@tableName)
  AND c.name = @columnName;

IF @type IS NOT NULL AND @type IN ('decimal', 'numeric')
BEGIN
    IF @prec < @minPrecision OR @scale < @minScale
    BEGIN
        DECLARE @p int = CASE WHEN @minPrecision < @minScale THEN @minScale ELSE @minPrecision END;
        DECLARE @sql nvarchar(max) = N'ALTER TABLE ' + @tableName +
            N' ALTER COLUMN [' + @columnName + N'] ' + @type + N'(' +
            CAST(@p AS nvarchar(10)) + N',' + CAST(@minScale AS nvarchar(10)) + N') ' +
            CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
        EXEC (@sql);
    END
END";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@tableName", tableName);
            cmd.Parameters.AddWithValue("@columnName", columnName);
            cmd.Parameters.AddWithValue("@minPrecision", minPrecision);
            cmd.Parameters.AddWithValue("@minScale", minScale);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureDecimalColumnType(SqlConnection cn, string tableName, string columnName, int precision, int scale, bool forceIfText, SqlTransaction tx = null)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
IF OBJECT_ID(@tableName, 'U') IS NULL
    RETURN;

DECLARE @type sysname;
DECLARE @prec int;
DECLARE @sc int;
DECLARE @nullable bit;

SELECT
    @type = ty.name,
    @prec = c.precision,
    @sc = c.scale,
    @nullable = c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@tableName)
  AND c.name = @columnName;

IF @type IS NULL
    RETURN;

DECLARE @sql nvarchar(max);

IF @type IN ('decimal', 'numeric')
BEGIN
    IF @prec < @precision OR @sc < @scale
    BEGIN
        SET @sql = N'ALTER TABLE ' + @tableName +
            N' ALTER COLUMN [' + @columnName + N'] ' + @type + N'(' +
            CAST(@precision AS nvarchar(10)) + N',' + CAST(@scale AS nvarchar(10)) + N') ' +
            CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
    END
END
ELSE IF @forceIfText = 1 AND @type IN ('varchar', 'nvarchar', 'char', 'nchar')
BEGIN
    SET @sql = N'ALTER TABLE ' + @tableName +
        N' ALTER COLUMN [' + @columnName + N'] decimal(' +
        CAST(@precision AS nvarchar(10)) + N',' + CAST(@scale AS nvarchar(10)) + N') ' +
        CASE WHEN @nullable = 1 THEN 'NULL' ELSE 'NOT NULL' END;
END

IF @sql IS NOT NULL EXEC (@sql);";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@tableName", tableName);
            cmd.Parameters.AddWithValue("@columnName", columnName);
            cmd.Parameters.AddWithValue("@precision", precision);
            cmd.Parameters.AddWithValue("@scale", scale);
            cmd.Parameters.AddWithValue("@forceIfText", forceIfText ? 1 : 0);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureAllStageColumnsText(SqlConnection cn, string tableName, SqlTransaction tx = null)
        {
            if (!TableExists(cn, tableName, tx))
                return;

            var cols = LoadColumns(cn, tableName, tx);
            string quotedTable = QuoteTable(tableName);

            foreach (var col in cols.Values)
            {
                if (string.Equals(col.Name, "ImportId", StringComparison.OrdinalIgnoreCase))
                    continue;

                string targetType = IsUnicodeType(col.TypeName) ? "nvarchar(MAX)" : "varchar(MAX)";

                if (IsTextType(col.TypeName))
                {
                    int len = GetCharLength(col.TypeName, col.MaxLength);
                    if (len == -1)
                        continue;
                }

                ExecuteAlter(cn, quotedTable, col.Name, targetType, col.IsNullable, tx);
            }
        }

        private static Dictionary<string, ColumnInfo> LoadColumns(SqlConnection cn, string table, SqlTransaction tx)
        {
            var result = new Dictionary<string, ColumnInfo>(StringComparer.OrdinalIgnoreCase);
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            cmd.CommandText = @"
SELECT c.name,
       ty.name AS type_name,
       c.max_length,
       c.precision,
       c.scale,
       c.is_nullable
FROM sys.columns c
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@t);";
            cmd.Parameters.AddWithValue("@t", table);
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var info = new ColumnInfo(
                    rdr.GetString(0),
                    rdr.GetString(1),
                    rdr.GetInt16(2),
                    rdr.GetByte(3),
                    rdr.GetByte(4),
                    rdr.GetBoolean(5));
                result[info.Name] = info;
            }
            return result;
        }

        private static bool TableExists(SqlConnection cn, string table, SqlTransaction tx)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandText = "SELECT OBJECT_ID(@t, 'U')";
            cmd.Parameters.AddWithValue("@t", table);
            var result = cmd.ExecuteScalar();
            return result != null && result != DBNull.Value;
        }

        private static string QuoteTable(string table)
        {
            if (string.IsNullOrWhiteSpace(table))
                return table;

            var parts = table.Split('.');
            if (parts.Length == 2)
                return $"{QuoteIdent(parts[0])}.{QuoteIdent(parts[1])}";

            return QuoteIdent(table);
        }

        private static string QuoteIdent(string name)
        {
            if (name == null)
                return "[]";
            return "[" + name.Replace("]", "]]") + "]";
        }

        private static bool IsUnicodeType(string typeName)
        {
            return typeName.Equals("nvarchar", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Equals("nchar", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTextType(string typeName)
        {
            return typeName.Equals("varchar", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Equals("nvarchar", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Equals("char", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Equals("nchar", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDecimalType(string typeName)
        {
            return typeName.Equals("decimal", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Equals("numeric", StringComparison.OrdinalIgnoreCase);
        }

        private static int GetCharLength(string typeName, short maxLength)
        {
            if (maxLength == -1)
                return -1;
            if (IsUnicodeType(typeName))
                return maxLength / 2;
            return maxLength;
        }

        private static string BuildTextTypeSql(string typeName, int length)
        {
            if (length == -1)
            {
                if (typeName.Equals("nvarchar", StringComparison.OrdinalIgnoreCase))
                    return "nvarchar(MAX)";
                return "varchar(MAX)";
            }

            return $"{typeName}({length})";
        }

        private static void ExecuteAlter(SqlConnection cn, string quotedTable, string columnName, string typeSql, bool isNullable, SqlTransaction tx)
        {
            using var cmd = CreateCommand(cn, tx);
            cmd.CommandTimeout = 0;
            string nullSql = isNullable ? "NULL" : "NOT NULL";
            cmd.CommandText = $"ALTER TABLE {quotedTable} ALTER COLUMN {QuoteIdent(columnName)} {typeSql} {nullSql};";
            cmd.ExecuteNonQuery();
        }

        private sealed class ColumnInfo
        {
            public ColumnInfo(string name, string typeName, short maxLength, byte precision, byte scale, bool isNullable)
            {
                Name = name;
                TypeName = typeName;
                MaxLength = maxLength;
                Precision = precision;
                Scale = scale;
                IsNullable = isNullable;
            }

            public string Name { get; }
            public string TypeName { get; }
            public short MaxLength { get; }
            public byte Precision { get; }
            public byte Scale { get; }
            public bool IsNullable { get; }
        }
    }
}
