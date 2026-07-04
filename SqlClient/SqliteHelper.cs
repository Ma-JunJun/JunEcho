using Microsoft.Data.Sqlite;
using System.Data;
using System.Data.Common;
using System.Threading;
using CommonModel.Common;
using SqlClient.Entity;

namespace SqlClient
{
    /// <summary>
    /// SQLite 数据库帮助类，提供数据库初始化及常规增删改查操作。
    /// </summary>
    public class SqliteHelper : IDisposable
    {
        private const string DbFileName = "JunEcho.db";
        private readonly string _connectionString;
        private readonly object _lock = new();
        private readonly SemaphoreSlim _asyncLock = new(1, 1);
        private bool _disposed;

        /// <summary>
        /// 数据库文件完整路径。
        /// </summary>
        public string DatabasePath { get; }

        /// <summary>
        /// 指示数据库连接当前是否已打开。
        /// </summary>
        public bool IsOpen { get; private set; }

        /// <summary>
        /// Initializes SqliteHelper. Database path resolved via AppDataPaths.
        /// Directory and file are auto-created if missing.
        /// </summary>
        public SqliteHelper()
        {
            AppDataPaths.EnsureDirectories();
            DatabasePath = AppDataPaths.Database;
            _connectionString = $"Data Source={DatabasePath}";

            Initialize();
        }

        /// <summary>
        /// 初始化数据库连接。若 JunEcho.db 不存在则自动创建。
        /// </summary>
        private void Initialize()
        {
            bool exists = File.Exists(DatabasePath);
            if (!exists)
            {
                // 显式创建空的数据库文件，用完立即释放文件锁
                using (File.Create(DatabasePath)) { }
            }

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            // 启用 WAL 模式以提升并发性能
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA journal_mode=WAL;";
                cmd.ExecuteNonQuery();
            }

            // 初始化业务表结构
            InitializeSchema(connection);

            IsOpen = true;
        }

        /// <summary>
        /// 初始化项目所需的数据库表结构。
        /// </summary>
        private void InitializeSchema(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();

            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS ""ScriptTitle"" (
                    ""p_id""          TEXT NOT NULL,
                    ""p_type""        TEXT NOT NULL,
                    ""p_displayname""  TEXT NOT NULL,
                    ""P_iconPath""    TEXT NOT NULL,
                    ""p_show""        INTEGER NOT NULL,
                    ""p_del""         INTEGER
                );
            ";
            cmd.ExecuteNonQuery();

           cmd.CommandText = @"
               CREATE TABLE IF NOT EXISTS ""Chat"" (
                   ""c_parent""   TEXT NOT NULL,
                   ""c_id""       TEXT NOT NULL,
                   ""c_content""  TEXT NOT NULL
               );
           ";
           cmd.ExecuteNonQuery();

            // 为 ScriptTitle 表插入默认种子数据（仅当表为空时）
            cmd.CommandText = "SELECT COUNT(*) FROM \"ScriptTitle\";";
            long count = (long)cmd.ExecuteScalar()!;
            if (count == 0)
            {
                cmd.CommandText = @"
                    INSERT INTO ""ScriptTitle"" (""p_id"", ""p_type"", ""p_displayname"", ""P_iconPath"", ""p_show"", ""p_del"")
                    VALUES (@id, 'content', '文本', 'Message', 1, NULL);
                ";
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@id", Guid.NewGuid().ToString());
                cmd.ExecuteNonQuery();
            }

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_chat_parent"" ON ""Chat"" (""c_parent"");
            ";
            cmd.ExecuteNonQuery();

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_chat_id"" ON ""Chat"" (""c_id"");
            ";
           cmd.ExecuteNonQuery();

            // ==================== Sources ====================

            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS ""Sources"" (
                    ""id""       TEXT NOT NULL,
                    ""group""    TEXT,
                    ""type""     TEXT,
                    ""source""   TEXT,
                    ""p_id""     TEXT,
                    ""order""    INTEGER,
                    ""tags""     TEXT,
                    ""filetype"" TEXT
                );
            ";
            cmd.ExecuteNonQuery();

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_sources_id"" ON ""Sources"" (""id"");
            ";
            cmd.ExecuteNonQuery();

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_sources_p_id"" ON ""Sources"" (""p_id"");
            ";
            cmd.ExecuteNonQuery();

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_sources_group"" ON ""Sources"" (""group"");
            ";
            cmd.ExecuteNonQuery();

            cmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS ""idx_sources_group_order"" ON ""Sources"" (""group"", ""order"");
            ";
            cmd.ExecuteNonQuery();
        }

        #region 连接管理

        /// <summary>
        /// 获取一个新的 SQLite 连接实例。
        /// </summary>
        private SqliteConnection GetConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            return connection;
        }

        #endregion

        #region 非查询执行（INSERT / UPDATE / DELETE / DDL）

        /// <summary>
        /// 执行非查询 SQL 语句（INSERT、UPDATE、DELETE、CREATE TABLE 等）。
        /// </summary>
        /// <param name="sql">要执行的 SQL 语句。</param>
        /// <param name="parameters">SQL 参数。</param>
        /// <returns>受影响的行数。</returns>
        public int ExecuteNonQuery(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            lock (_lock)
            {
                using var connection = GetConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                if (parameters is { Length: > 0 })
                {
                    cmd.Parameters.AddRange(parameters);
                }
                return cmd.ExecuteNonQuery();
            }
        }

        private async Task<int> ExecuteNonQueryWithLockAsync(string sql, params SqliteParameter[] parameters)
        {
            await _asyncLock.WaitAsync();
            try
            {
                using var connection = GetConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                if (parameters is { Length: > 0 })
                {
                    cmd.Parameters.AddRange(parameters);
                }
                return await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                _asyncLock.Release();
            }
        }

        /// <summary>
        /// 执行非查询 SQL 语句（异步版本）。
        /// </summary>
        public async Task<int> ExecuteNonQueryAsync(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            using var connection = GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            if (parameters is { Length: > 0 })
            {
                cmd.Parameters.AddRange(parameters);
            }
            return await cmd.ExecuteNonQueryAsync();
        }

        #endregion

        #region 查询 - 标量值

        /// <summary>
        /// 执行查询并返回第一行第一列的值。
        /// </summary>
        /// <typeparam name="T">返回值类型。</typeparam>
        /// <param name="sql">查询 SQL 语句。</param>
        /// <param name="parameters">SQL 参数。</param>
        /// <returns>查询结果的第一行第一列，若结果为空则返回 default(T)。</returns>
        public T? ExecuteScalar<T>(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            lock (_lock)
            {
                using var connection = GetConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                if (parameters is { Length: > 0 })
                {
                    cmd.Parameters.AddRange(parameters);
                }

                object? result = cmd.ExecuteScalar();
                if (result is null || result == DBNull.Value)
                {
                    return default;
                }
                return (T)Convert.ChangeType(result, typeof(T));
            }
        }

        /// <summary>
        /// 执行查询并返回第一行第一列的值（异步版本）。
        /// </summary>
        public async Task<T?> ExecuteScalarAsync<T>(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            using var connection = GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            if (parameters is { Length: > 0 })
            {
                cmd.Parameters.AddRange(parameters);
            }

            object? result = await cmd.ExecuteScalarAsync();
            if (result is null || result == DBNull.Value)
            {
                return default;
            }
            return (T)Convert.ChangeType(result, typeof(T));
        }

        #endregion

        #region 查询 - 读取器

        /// <summary>
        /// 执行查询并使用 DataReader 逐行处理结果。
        /// </summary>
        /// <param name="sql">查询 SQL 语句。</param>
        /// <param name="readAction">处理每一行的回调，参数为 SqliteDataReader。</param>
        /// <param name="parameters">SQL 参数。</param>
        public void ExecuteReader(string sql, Action<SqliteDataReader> readAction, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);
            ArgumentNullException.ThrowIfNull(readAction);

            lock (_lock)
            {
                using var connection = GetConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                if (parameters is { Length: > 0 })
                {
                    cmd.Parameters.AddRange(parameters);
                }

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    readAction(reader);
                }
            }
        }

        /// <summary>
        /// 执行查询并使用 DataReader 逐行处理结果（异步版本）。
        /// </summary>
        public async Task ExecuteReaderAsync(string sql, Action<SqliteDataReader> readAction, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);
            ArgumentNullException.ThrowIfNull(readAction);

            using var connection = GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            if (parameters is { Length: > 0 })
            {
                cmd.Parameters.AddRange(parameters);
            }

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                readAction(reader);
            }
        }

        /// <summary>
        /// 执行查询并返回 DataTable。
        /// </summary>
        /// <param name="sql">查询 SQL 语句。</param>
        /// <param name="parameters">SQL 参数。</param>
        /// <returns>包含查询结果的 DataTable。</returns>
        public DataTable ExecuteDataTable(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            lock (_lock)
            {
                using var connection = GetConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = sql;
                if (parameters is { Length: > 0 })
                {
                    cmd.Parameters.AddRange(parameters);
                }

                using var reader = cmd.ExecuteReader();
                var table = new DataTable();
                table.Load(reader);
                return table;
            }
        }

        /// <summary>
        /// 执行查询并返回 DataTable（异步版本）。
        /// </summary>
        public async Task<DataTable> ExecuteDataTableAsync(string sql, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);

            using var connection = GetConnection();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            if (parameters is { Length: > 0 })
            {
                cmd.Parameters.AddRange(parameters);
            }

            using var reader = await cmd.ExecuteReaderAsync();
            var table = new DataTable();
            table.Load(reader);
            return table;
        }

        #endregion

        #region 便捷方法：是否存在

        /// <summary>
        /// 判断指定表是否存在于数据库中。
        /// </summary>
        public bool TableExists(string tableName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);

            string sql = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@name;";
            int count = ExecuteScalar<int>(sql, new SqliteParameter("@name", tableName));
            return count > 0;
        }

        #endregion

        #region 便捷方法：创建表

        /// <summary>
        /// 创建表（如果表不存在）。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="columnsDefinition">列定义，例如 "Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL"。</param>
        /// <returns>实际受影响的行数。</returns>
        public int CreateTableIfNotExists(string tableName, string columnsDefinition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
            ArgumentException.ThrowIfNullOrWhiteSpace(columnsDefinition);

            string sql = $"CREATE TABLE IF NOT EXISTS [{tableName}] ({columnsDefinition});";
            return ExecuteNonQuery(sql);
        }

        #endregion

        #region 便捷方法：INSERT

        /// <summary>
        /// 向指定表插入一行数据。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="columnValues">列名与值的键值对。</param>
        /// <returns>受影响的行数。</returns>
        public int Insert(string tableName, Dictionary<string, object> columnValues)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
            ArgumentNullException.ThrowIfNull(columnValues);
            if (columnValues.Count == 0)
                throw new ArgumentException("至少需要一列数据。", nameof(columnValues));

            var columns = new List<string>();
            var valuePlaceholders = new List<string>();
            var parameters = new List<SqliteParameter>();

            foreach (var kvp in columnValues)
            {
                string paramName = $"@p_{kvp.Key}";
                columns.Add($"[{kvp.Key}]");
                valuePlaceholders.Add(paramName);
                parameters.Add(new SqliteParameter(paramName, kvp.Value ?? DBNull.Value));
            }

            string sql = $"INSERT INTO [{tableName}] ({string.Join(", ", columns)}) VALUES ({string.Join(", ", valuePlaceholders)});";
            return ExecuteNonQuery(sql, parameters.ToArray());
        }

        /// <summary>
        /// 向指定表插入一行数据并返回自增主键的值。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="columnValues">列名与值的键值对。</param>
        /// <returns>新插入行的 rowid。</returns>
        public long InsertAndGetId(string tableName, Dictionary<string, object> columnValues)
        {
            Insert(tableName, columnValues);
            return ExecuteScalar<long>("SELECT last_insert_rowid();");
        }

        #endregion

        #region 便捷方法：UPDATE

        /// <summary>
        /// 更新指定表中满足条件的行。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="columnValues">要更新的列名与值的键值对。</param>
        /// <param name="whereClause">WHERE 条件子句（不含 WHERE 关键字），例如 "Id = @id"。</param>
        /// <param name="whereParameters">WHERE 子句中的参数。</param>
        /// <returns>受影响的行数。</returns>
        public int Update(string tableName, Dictionary<string, object> columnValues, string whereClause, params SqliteParameter[] whereParameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
            ArgumentNullException.ThrowIfNull(columnValues);
            if (columnValues.Count == 0)
                throw new ArgumentException("至少需要一列数据。", nameof(columnValues));

            var setClauses = new List<string>();
            var allParams = new List<SqliteParameter>();

            foreach (var kvp in columnValues)
            {
                string paramName = $"@s_{kvp.Key}";
                setClauses.Add($"[{kvp.Key}] = {paramName}");
                allParams.Add(new SqliteParameter(paramName, kvp.Value ?? DBNull.Value));
            }

            if (whereParameters is { Length: > 0 })
            {
                allParams.AddRange(whereParameters);
            }

            string wherePart = string.IsNullOrWhiteSpace(whereClause) ? "" : $" WHERE {whereClause}";
            string sql = $"UPDATE [{tableName}] SET {string.Join(", ", setClauses)}{wherePart};";
            return ExecuteNonQuery(sql, allParams.ToArray());
        }

        #endregion

        #region 便捷方法：DELETE

        /// <summary>
        /// 删除指定表中满足条件的行。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="whereClause">WHERE 条件子句（不含 WHERE 关键字）。若为空则删除全部行。</param>
        /// <param name="parameters">WHERE 子句中的参数。</param>
        /// <returns>受影响的行数。</returns>
        public int Delete(string tableName, string? whereClause = null, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);

            string wherePart = string.IsNullOrWhiteSpace(whereClause) ? "" : $" WHERE {whereClause}";
            string sql = $"DELETE FROM [{tableName}]{wherePart};";
            return ExecuteNonQuery(sql, parameters);
        }

        #endregion

        #region 便捷方法：SELECT

        /// <summary>
        /// 查询指定表中的所有行。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="columns">要查询的列，默认为 "*"。</param>
        /// <param name="whereClause">WHERE 条件子句（不含 WHERE 关键字），可选。</param>
        /// <param name="orderBy">ORDER BY 子句（不含 ORDER BY 关键字），可选。</param>
        /// <param name="parameters">WHERE 子句中的参数。</param>
        /// <returns>包含查询结果的 DataTable。</returns>
        public DataTable Select(string tableName, string columns = "*", string? whereClause = null, string? orderBy = null, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);

            var sqlBuilder = new System.Text.StringBuilder();
            sqlBuilder.Append($"SELECT {columns} FROM [{tableName}]");

            if (!string.IsNullOrWhiteSpace(whereClause))
            {
                sqlBuilder.Append($" WHERE {whereClause}");
            }

            if (!string.IsNullOrWhiteSpace(orderBy))
            {
                sqlBuilder.Append($" ORDER BY {orderBy}");
            }

            sqlBuilder.Append(';');
            return ExecuteDataTable(sqlBuilder.ToString(), parameters);
        }

        #endregion

        #region 事务

        /// <summary>
        /// 在事务中执行一组操作。若操作过程中抛出异常则自动回滚。
        /// </summary>
        /// <param name="action">要在事务中执行的操作，参数为 SqliteTransaction。</param>
        public void ExecuteTransaction(Action<SqliteTransaction> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            lock (_lock)
            {
                using var connection = GetConnection();
                using var transaction = connection.BeginTransaction();
                try
                {
                    action(transaction);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// 在事务中执行一组操作（异步版本）。
        /// </summary>
        public async Task ExecuteTransactionAsync(Func<SqliteTransaction, Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            using var connection = GetConnection();
            using var transaction = connection.BeginTransaction();
            try
            {
                await action(transaction);
                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        #endregion

        #region 批量操作

        /// <summary>
        /// 批量插入数据（使用事务包裹，性能更高）。
        /// </summary>
        /// <param name="tableName">表名。</param>
        /// <param name="rows">多行数据，每行为列名与值的键值对。</param>
        /// <returns>总共插入的行数。</returns>
        public int BulkInsert(string tableName, IEnumerable<Dictionary<string, object>> rows)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
            ArgumentNullException.ThrowIfNull(rows);

            int total = 0;
            ExecuteTransaction(transaction =>
            {
                foreach (var row in rows)
                {
                    if (row.Count == 0) continue;

                    var columns = new List<string>();
                    var valuePlaceholders = new List<string>();
                    var parameters = new List<SqliteParameter>();

                    foreach (var kvp in row)
                    {
                        string paramName = $"@p_{kvp.Key}";
                        columns.Add($"[{kvp.Key}]");
                        valuePlaceholders.Add(paramName);
                        parameters.Add(new SqliteParameter(paramName, kvp.Value ?? DBNull.Value));
                    }

                    string sql = $"INSERT INTO [{tableName}] ({string.Join(", ", columns)}) VALUES ({string.Join(", ", valuePlaceholders)});";

                    using var cmd = transaction.Connection!.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = sql;
                    cmd.Parameters.AddRange(parameters.ToArray());
                    total += cmd.ExecuteNonQuery();
                }
            });

            return total;
        }

        #endregion

        #region 实体查询与映射

        /// <summary>
        /// 执行查询并通过自定义映射函数将结果转换为实体列表。
        /// </summary>
        /// <typeparam name="T">实体类型。</typeparam>
        /// <param name="sql">查询 SQL。</param>
        /// <param name="mapper">行映射函数，参数为 SqliteDataReader。</param>
        /// <param name="parameters">SQL 参数。</param>
        /// <returns>实体列表。</returns>
        public List<T> QueryList<T>(string sql, Func<SqliteDataReader, T> mapper, params SqliteParameter[] parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sql);
            ArgumentNullException.ThrowIfNull(mapper);

            var result = new List<T>();
            ExecuteReader(sql, reader => result.Add(mapper(reader)), parameters);
            return result;
        }

        /// <summary>
        /// 执行查询并返回单个实体。若无结果则返回 default。
        /// </summary>
        /// <typeparam name="T">实体类型。</typeparam>
        /// <param name="sql">查询 SQL。</param>
        /// <param name="mapper">行映射函数。</param>
        /// <param name="parameters">SQL 参数。</param>
        /// <returns>单个实体，若无结果返回 default(T)。</returns>
        public T? QuerySingle<T>(string sql, Func<SqliteDataReader, T> mapper, params SqliteParameter[] parameters)
        {
            var list = QueryList(sql, mapper, parameters);
            return list.Count > 0 ? list[0] : default;
        }

        // ==================== ScriptTitle ====================

        /// <summary>DataReader → ScriptTitle 映射。</summary>
        private static ScriptTitle MapScriptTitle(SqliteDataReader reader)
        {
            return new ScriptTitle
            {
                PId          = reader.GetString(reader.GetOrdinal("p_id")),
                PType        = reader.GetString(reader.GetOrdinal("p_type")),
                PDisplayName = reader.GetString(reader.GetOrdinal("p_displayname")),
                PIconPath    = reader.GetString(reader.GetOrdinal("P_iconPath")),
                PShow        = reader.GetInt32(reader.GetOrdinal("p_show")),
                PDel         = reader.IsDBNull(reader.GetOrdinal("p_del")) ? null : reader.GetInt32(reader.GetOrdinal("p_del")),
            };
        }

        /// <summary>获取所有 ScriptTitle（含已删除）。</summary>
        public List<ScriptTitle> GetAllScriptTitles()
        {
            return QueryList("SELECT * FROM ScriptTitle;", MapScriptTitle);
        }

        /// <summary>获取所有未删除的 ScriptTitle。</summary>
        public List<ScriptTitle> GetVisibleScriptTitles()
        {
            return QueryList(
                "SELECT * FROM ScriptTitle WHERE p_del IS NULL OR p_del = 0;",
                MapScriptTitle);
        }

        /// <summary>根据 p_id 获取单个 ScriptTitle。</summary>
        public ScriptTitle? GetScriptTitleById(string id)
        {
            return QuerySingle(
                "SELECT * FROM ScriptTitle WHERE p_id = @id;",
                MapScriptTitle,
                new SqliteParameter("@id", id));
        }

        /// <summary>根据 p_id 删除 ScriptTitle（软删除）。</summary>
        public int SoftDeleteScriptTitle(string id)
        {
            return Update("ScriptTitle",
                new Dictionary<string, object> { ["p_del"] = 1 },
                "p_id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>使用实体更新 ScriptTitle。</summary>
        public int UpdateScriptTitle(ScriptTitle entity)
        {
            return Update("ScriptTitle",
                new Dictionary<string, object>
                {
                    ["p_type"]        = entity.PType,
                    ["p_displayname"]  = entity.PDisplayName,
                    ["P_iconPath"]    = entity.PIconPath,
                    ["p_show"]        = entity.PShow,
                    ["p_del"]         = (object?)entity.PDel ?? DBNull.Value,
                },
                "p_id = @id",
                new SqliteParameter("@id", entity.PId));
        }

        /// <summary>使用实体插入 ScriptTitle。</summary>
        public int InsertScriptTitle(ScriptTitle entity)
        {
            return Insert("ScriptTitle", new Dictionary<string, object>
            {
                ["p_id"]          = entity.PId,
                ["p_type"]        = entity.PType,
                ["p_displayname"]  = entity.PDisplayName,
                ["P_iconPath"]    = entity.PIconPath,
                ["p_show"]        = entity.PShow,
                ["p_del"]         = (object?)entity.PDel ?? DBNull.Value,
            });
        }

        public async Task<int> InsertScriptTitleAsync(ScriptTitle entity)
        {
            return await ExecuteNonQueryWithLockAsync(
                "INSERT INTO ScriptTitle (p_id, p_type, p_displayname, P_iconPath, p_show, p_del) VALUES (@id, @type, @name, @icon, @show, @del);",
                new SqliteParameter("@id", entity.PId),
                new SqliteParameter("@type", entity.PType),
                new SqliteParameter("@name", entity.PDisplayName),
                new SqliteParameter("@icon", entity.PIconPath),
                new SqliteParameter("@show", entity.PShow),
                new SqliteParameter("@del", (object?)entity.PDel ?? DBNull.Value));
        }

        public async Task<int> UpdateScriptTitleAsync(ScriptTitle entity)
        {
            return await ExecuteNonQueryWithLockAsync(
                "UPDATE ScriptTitle SET p_type = @type, p_displayname = @name, P_iconPath = @icon, p_show = @show, p_del = @del WHERE p_id = @id;",
                new SqliteParameter("@type", entity.PType),
                new SqliteParameter("@name", entity.PDisplayName),
                new SqliteParameter("@icon", entity.PIconPath),
                new SqliteParameter("@show", entity.PShow),
                new SqliteParameter("@del", (object?)entity.PDel ?? DBNull.Value),
                new SqliteParameter("@id", entity.PId));
        }

        public async Task<int> SoftDeleteScriptTitleAsync(string id)
        {
            return await ExecuteNonQueryWithLockAsync(
                "UPDATE ScriptTitle SET p_del = 1 WHERE p_id = @id;",
                new SqliteParameter("@id", id));
        }

        // ==================== Chat ====================

        /// <summary>DataReader → Chat 映射。</summary>
        private static Chat MapChat(SqliteDataReader reader)
        {
            return new Chat
            {
                CParent  = reader.GetString(reader.GetOrdinal("c_parent")),
                CId      = reader.GetString(reader.GetOrdinal("c_id")),
                CContent = reader.GetString(reader.GetOrdinal("c_content")),
            };
        }

        /// <summary>根据父脚本 ID 获取所有对话。</summary>
        public List<Chat> GetChatsByParent(string parentId)
        {
            return QueryList(
                "SELECT * FROM Chat WHERE c_parent = @parent;",
                MapChat,
                new SqliteParameter("@parent", parentId));
        }

        /// <summary>获取全部 Chat（用于一次性内存建树，避免 N+1 查询）。</summary>
        public List<Chat> GetAllChats()
        {
            return QueryList(
                "SELECT * FROM Chat;",
                MapChat);
        }

        /// <summary>根据 c_id 获取单条对话。</summary>
        public Chat? GetChatById(string chatId)
        {
            return QuerySingle(
                "SELECT * FROM Chat WHERE c_id = @id;",
                MapChat,
                new SqliteParameter("@id", chatId));
        }

        /// <summary>根据父脚本 ID 删除所有对话。</summary>
        public int DeleteChatsByParent(string parentId)
        {
            return Delete("Chat", "c_parent = @parent",
                new SqliteParameter("@parent", parentId));
        }

        /// <summary>Delete a single Chat by its c_id.</summary>
        public int DeleteChat(string id)
        {
            return Delete("Chat", "c_id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>使用实体插入 Chat。</summary>
        public int InsertChat(Chat entity)
        {
            return Insert("Chat", new Dictionary<string, object>
            {
                ["c_parent"]  = entity.CParent,
                ["c_id"]      = entity.CId,
                ["c_content"] = entity.CContent,
            });
        }

        /// <summary>使用实体更新 Chat 内容。</summary>
        public int UpdateChat(Chat entity)
        {
            return Update("Chat",
                new Dictionary<string, object>
                {
                    ["c_content"] = entity.CContent,
                },
                "c_id = @id",
                new SqliteParameter("@id", entity.CId));
        }

        /// <summary>更新 Chat 的父级关系（拖放节点时用）。</summary>
        public int UpdateChatParent(string childId, string newParentId)
        {
            return Update("Chat",
                new Dictionary<string, object>
                {
                    ["c_parent"] = newParentId,
                },
                "c_id = @id",
                new SqliteParameter("@id", childId));
        }

        public async Task<int> InsertChatAsync(Chat entity)
        {
            return await ExecuteNonQueryWithLockAsync(
                "INSERT INTO Chat (c_parent, c_id, c_content) VALUES (@parent, @id, @content);",
                new SqliteParameter("@parent", entity.CParent),
                new SqliteParameter("@id", entity.CId),
                new SqliteParameter("@content", entity.CContent));
        }

        public async Task<int> UpdateChatContentAsync(string chatId, string newContent)
        {
            return await ExecuteNonQueryWithLockAsync(
                "UPDATE Chat SET c_content = @content WHERE c_id = @id;",
                new SqliteParameter("@content", newContent),
                new SqliteParameter("@id", chatId));
        }

        public async Task<int> UpdateChatParentAsync(string childId, string newParentId)
        {
            return await ExecuteNonQueryWithLockAsync(
                "UPDATE Chat SET c_parent = @parent WHERE c_id = @id;",
                new SqliteParameter("@parent", newParentId),
                new SqliteParameter("@id", childId));
        }

        public async Task<int> DeleteChatAsync(string id)
        {
            return await ExecuteNonQueryWithLockAsync(
                "DELETE FROM Chat WHERE c_id = @id;",
                new SqliteParameter("@id", id));
        }

        public async Task<int> DeleteChatsByIdsAsync(IEnumerable<string> ids)
        {
            var idList = ids.ToList();
            if (idList.Count == 0) return 0;
            var parameters = new List<SqliteParameter>();
            var placeholders = new List<string>();
            for (int i = 0; i < idList.Count; i++)
            {
                var p = $"@id{i}";
                placeholders.Add(p);
                parameters.Add(new SqliteParameter(p, idList[i]));
            }
            return await ExecuteNonQueryWithLockAsync(
                $"DELETE FROM Chat WHERE c_id IN ({string.Join(", ", placeholders)});",
                parameters.ToArray());
        }

        public async Task<int> DeleteChatsByParentAsync(string parentId)
        {
            return await ExecuteNonQueryWithLockAsync(
                "DELETE FROM Chat WHERE c_parent = @parent;",
                new SqliteParameter("@parent", parentId));
        }

       #endregion

        // ==================== Sources ====================

        /// <summary>DataReader → Sources 映射。</summary>
        private static Sources MapSources(SqliteDataReader reader)
        {
            return new Sources
            {
                Id       = reader.GetString(reader.GetOrdinal("id")),
                Group    = reader.IsDBNull(reader.GetOrdinal("group"))    ? null : reader.GetString(reader.GetOrdinal("group")),
                Type     = reader.IsDBNull(reader.GetOrdinal("type"))     ? null : reader.GetString(reader.GetOrdinal("type")),
                Source   = reader.IsDBNull(reader.GetOrdinal("source"))   ? null : reader.GetString(reader.GetOrdinal("source")),
                PId      = reader.IsDBNull(reader.GetOrdinal("p_id"))     ? null : reader.GetString(reader.GetOrdinal("p_id")),
                Order    = reader.IsDBNull(reader.GetOrdinal("order"))    ? null : reader.GetInt32(reader.GetOrdinal("order")),
                Tags     = reader.IsDBNull(reader.GetOrdinal("tags"))     ? null : reader.GetString(reader.GetOrdinal("tags")),
                FileType = reader.IsDBNull(reader.GetOrdinal("filetype")) ? null : reader.GetString(reader.GetOrdinal("filetype")),
            };
        }

        /// <summary>获取所有 Sources。</summary>
        public List<Sources> GetAllSources()
        {
            return QueryList("SELECT * FROM Sources ORDER BY \"group\", \"order\";", MapSources);
        }

        /// <summary>根据 id 获取单个 Sources。</summary>
        public Sources? GetSourceById(string id)
        {
            return QuerySingle(
                "SELECT * FROM Sources WHERE id = @id;",
                MapSources,
                new SqliteParameter("@id", id));
        }

        /// <summary>根据 type 获取 Sources（按 group、order 排序）。</summary>
        public List<Sources> GetSourcesByType(string type)
        {
            return QueryList(
                "SELECT * FROM Sources WHERE \"type\" = @type ORDER BY \"group\", \"order\";",
                MapSources,
                new SqliteParameter("@type", type));
        }

        /// <summary>根据 group 获取分组内的 Sources（按 order 排序）。</summary>
        public List<Sources> GetSourcesByGroup(string group)
        {
            return QueryList(
                "SELECT * FROM Sources WHERE \"group\" = @group ORDER BY \"order\";",
                MapSources,
                new SqliteParameter("@group", group));
        }

        /// <summary>根据 p_id 获取关联的 Sources。</summary>
        public List<Sources> GetSourcesByPId(string pId)
        {
            return QueryList(
                "SELECT * FROM Sources WHERE p_id = @pId;",
                MapSources,
                new SqliteParameter("@pId", pId));
        }

        /// <summary>使用实体插入 Sources。</summary>
        public int InsertSource(Sources entity)
        {
            return Insert("Sources", new Dictionary<string, object>
            {
                ["id"]       = entity.Id,
                ["group"]    = (object?)entity.Group ?? DBNull.Value,
                ["type"]     = (object?)entity.Type ?? DBNull.Value,
                ["source"]   = (object?)entity.Source ?? DBNull.Value,
                ["p_id"]     = (object?)entity.PId ?? DBNull.Value,
                ["order"]    = (object?)entity.Order ?? DBNull.Value,
                ["tags"]     = (object?)entity.Tags ?? DBNull.Value,
                ["filetype"] = (object?)entity.FileType ?? DBNull.Value,
            });
        }

        /// <summary>使用实体更新 Sources。</summary>
        public int UpdateSource(Sources entity)
        {
            return Update("Sources",
                new Dictionary<string, object>
                {
                    ["group"]    = (object?)entity.Group ?? DBNull.Value,
                    ["type"]     = (object?)entity.Type ?? DBNull.Value,
                    ["source"]   = (object?)entity.Source ?? DBNull.Value,
                    ["p_id"]     = (object?)entity.PId ?? DBNull.Value,
                    ["order"]    = (object?)entity.Order ?? DBNull.Value,
                    ["tags"]     = (object?)entity.Tags ?? DBNull.Value,
                    ["filetype"] = (object?)entity.FileType ?? DBNull.Value,
                },
                "id = @id",
                new SqliteParameter("@id", entity.Id));
        }

        /// <summary>根据 id 删除单条 Sources 记录。</summary>
        public int DeleteSource(string id)
        {
            return Delete("Sources", "id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>根据 group 删除整组 Sources 记录。</summary>
        public int DeleteSourcesByGroup(string group)
        {
            return Delete("Sources", "\"group\" = @group",
                new SqliteParameter("@group", group));
        }

        /// <summary>更新 Sources 记录的 p_id（用于跨组拖动）。</summary>
        public int UpdateSourcePId(string id, string? newPId)
        {
            return Update("Sources",
                new Dictionary<string, object> { ["p_id"] = (object?)newPId ?? DBNull.Value },
                "id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>更新 Sources 记录的排序顺序。</summary>
        public int UpdateSourceOrder(string id, int newOrder)
        {
            return Update("Sources",
                new Dictionary<string, object> { ["order"] = newOrder },
                "id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>更新 Sources 记录的 group 和 tags 字段。</summary>
        public int UpdateSourceGroupAndTags(string id, string? newGroup, string? newTags)
        {
            return Update("Sources",
                new Dictionary<string, object>
                {
                    ["group"] = (object?)newGroup ?? DBNull.Value,
                    ["tags"] = (object?)newTags ?? DBNull.Value
                },
                "id = @id",
                new SqliteParameter("@id", id));
        }

        /// <summary>根据 p_id 删除所有子项 Sources 记录。</summary>
        public int DeleteSourcesByPId(string pId)
        {
            return Delete("Sources", "p_id = @pId",
                new SqliteParameter("@pId", pId));
        }

        /// <summary>更新 Sources 记录的 tags 字段。</summary>
        public int UpdateSourceTags(string id, string? newTags)
        {
            return Update("Sources",
                new Dictionary<string, object> { ["tags"] = (object?)newTags ?? DBNull.Value },
                "id = @id",
                new SqliteParameter("@id", id));
        }

        #region IDisposable

        public void Dispose()
        {
            if (_disposed) return;
                _asyncLock.Dispose();
            _disposed = true;
            IsOpen = false;

            // 尝试清理 WAL 文件
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // 静默处理
            }

            GC.SuppressFinalize(this);
        }

        #endregion
    }
}


