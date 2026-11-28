
namespace ChatSimproAI.Models.DataSources
{
    public enum DatabaseProvider
    {
        SQLite,
        MySQL,
        SQLServer
    }

    public class DataSourceConfig
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Name { get; set; } = string.Empty;

        public DatabaseProvider Provider { get; set; }

        public string ConnectionString { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = true;

        public bool ReadOnly { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
    public class DatabaseSchema
    {
        public string DatabaseName { get; set; } = string.Empty;

        public string Provider { get; set; } = string.Empty;

        public List<TableSchema> Tables { get; set; } = new();
    }
    public class TableSchema
    {
        public string Name { get; set; } = string.Empty;

        public string Type { get; set; } = "TABLE";

        public List<ColumnSchema> Columns { get; set; } = new();

        public List<ForeignKeySchema> ForeignKeys { get; set; } = new();
    }

    public class ForeignKeySchema
    {
        public int ConstraintId { get; set; }

        public int Sequence { get; set; }

        public string Column { get; set; } = string.Empty;

        public string ReferencedTable { get; set; } = string.Empty;

        public string ReferencedColumn { get; set; } = string.Empty;
    }

    public class ColumnSchema
    {
        public string Name { get; set; } = string.Empty;

        public string DataType { get; set; } = string.Empty;

        public bool IsNullable { get; set; }

        public bool IsPrimaryKey { get; set; }
    }
}
