using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    /// <summary>
    /// Thin SQL Server helper. The connection string "BakBakDB" lives in App.config.
    /// Always pass user input through parameters (Db.P), never by string concatenation.
    /// </summary>
    internal static class Db
    {
        private static string ConnectionString
        {
            get
            {
                var setting = ConfigurationManager.ConnectionStrings["BakBakDB"];
                if (setting == null)
                    throw new InvalidOperationException("Connection string 'BakBakDB' was not found in App.config.");
                return setting.ConnectionString;
            }
        }

        public static SqlConnection OpenConnection()
        {
            var conn = new SqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        public static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (var conn = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, conn))
            using (var adapter = new SqlDataAdapter(cmd))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        public static object Scalar(string sql, params SqlParameter[] parameters)
        {
            using (var conn = OpenConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteScalar();
            }
        }

        public static int Count(string sql, params SqlParameter[] parameters)
        {
            return Convert.ToInt32(Scalar(sql, parameters));
        }

        public static int Execute(string sql, params SqlParameter[] parameters)
        {
            using (var conn = OpenConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Runs several commands as one all-or-nothing unit (used when placing an order).
        /// Anything thrown inside <paramref name="work"/> rolls everything back.
        /// </summary>
        public static T InTransaction<T>(Func<SqlConnection, SqlTransaction, T> work)
        {
            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    T result = work(conn, tx);
                    tx.Commit();
                    return result;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        /// <summary>Name of the database in the connection string.</summary>
        public static string DatabaseName
        {
            get { return new SqlConnectionStringBuilder(ConnectionString).InitialCatalog; }
        }

        /// <summary>Runs one long command (backup) with no timeout.</summary>
        public static object ExecuteLong(string sql, params SqlParameter[] parameters)
        {
            using (var conn = OpenConnection())
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.CommandTimeout = 0;
                if (parameters != null) cmd.Parameters.AddRange(parameters);
                return cmd.ExecuteScalar();
            }
        }

        /// <summary>Runs a command on the master database (needed to restore the app's own database).</summary>
        public static void ExecuteOnMaster(string sql, params SqlParameter[] parameters)
        {
            var builder = new SqlConnectionStringBuilder(ConnectionString);
            builder.InitialCatalog = "master";
            builder.Pooling = false;
            using (var conn = new SqlConnection(builder.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.CommandTimeout = 0;
                    if (parameters != null) cmd.Parameters.AddRange(parameters);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Builds a safe LIKE pattern: %text% with wildcard characters escaped.</summary>
        public static string Like(string text)
        {
            text = (text ?? "").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
            return "%" + text + "%";
        }
    }
}
