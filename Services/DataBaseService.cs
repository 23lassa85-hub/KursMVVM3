using KursMVVM.Models;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace KursMVVM.Services;

public class DataBaseService
{
    private readonly string _connectionString;
    private readonly string _dbPath;

    public DataBaseService(string dbFileName = "kurs.db")
    {
        _dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dbFileName);
        _connectionString = $"Data Source={_dbPath};Foreign Keys=True;";

        if (!File.Exists(_dbPath))
        {
            CreateDatabase();
        }
        else
        {
            EnsureNewTables();
        }
    }

    public string DatabasePath => _dbPath;

    private SqliteConnection CreateConnection() => new SqliteConnection(_connectionString);

    #region === СОЗДАНИЕ БАЗЫ ДАННЫХ ===

    public void CreateDatabase()
    {
        var directory = Path.GetDirectoryName(_dbPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var connection = CreateConnection();
        connection.Open();

        using var transaction = connection.BeginTransaction();
        try
        {
            using (var cmd = new SqliteCommand("PRAGMA foreign_keys = ON;", connection, transaction))
                cmd.ExecuteNonQuery();

            CreateAllTables(connection, transaction);
            SeedAllData(connection, transaction);

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private void EnsureNewTables()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            using (var checkCmd = new SqliteCommand(
                "SELECT name FROM sqlite_master WHERE type='table' AND name='Фирмы';",
                connection, transaction))
            {
                var result = checkCmd.ExecuteScalar();
                if (result is null)
                {
                    using (var cmd = new SqliteCommand("PRAGMA foreign_keys = ON;", connection, transaction))
                        cmd.ExecuteNonQuery();

                    CreateAllTables(connection, transaction);
                    SeedAllData(connection, transaction);
                }
            }
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private void CreateAllTables(SqliteConnection conn, SqliteTransaction tr)
    {
        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Фирмы (
                название_фирмы      TEXT PRIMARY KEY,
                юридический_адрес   TEXT    NOT NULL,
                телефон             TEXT    NOT NULL
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_фирмы_адрес ON Фирмы(юридический_адрес);");

        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS АЗС (
                код_азс         INTEGER PRIMARY KEY AUTOINCREMENT,
                название_фирмы  TEXT    NOT NULL,
                адрес_азс       TEXT    NOT NULL,
                CONSTRAINT fk_азс_фирма
                    FOREIGN KEY (название_фирмы) REFERENCES Фирмы(название_фирмы)
                    ON DELETE RESTRICT ON UPDATE CASCADE
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_азс_фирма ON АЗС(название_фирмы);");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_азс_адрес ON АЗС(адрес_азс);");

        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Топливо (
                код_топлива         INTEGER PRIMARY KEY AUTOINCREMENT,
                вид_топлива         TEXT    NOT NULL,
                единица_измерения   TEXT    NOT NULL,
                цена_руб            REAL    NOT NULL,
                CONSTRAINT chk_цена_положительная CHECK (цена_руб > 0)
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_топливо_вид ON Топливо(вид_топлива);");

        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS ФирмыТопливо (
                название_фирмы  TEXT    NOT NULL,
                код_топлива     INTEGER NOT NULL,
                PRIMARY KEY (название_фирмы, код_топлива),
                CONSTRAINT fk_фт_фирма
                    FOREIGN KEY (название_фирмы) REFERENCES Фирмы(название_фирмы)
                    ON DELETE RESTRICT ON UPDATE CASCADE,
                CONSTRAINT fk_фт_топливо
                    FOREIGN KEY (код_топлива) REFERENCES Топливо(код_топлива)
                    ON DELETE RESTRICT ON UPDATE CASCADE
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_фт_топливо ON ФирмыТопливо(код_топлива);");

        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Клиенты (
                карт_счет   TEXT PRIMARY KEY,
                фио         TEXT    NOT NULL,
                адрес       TEXT    NOT NULL,
                телефон     TEXT    NOT NULL
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_клиенты_фио ON Клиенты(фио);");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_клиенты_телефон ON Клиенты(телефон);");

        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Продажи (
                id_продажи      INTEGER PRIMARY KEY AUTOINCREMENT,
                дата_продажи    DATE    NOT NULL,
                карт_счет       TEXT    NOT NULL,
                код_азс         INTEGER NOT NULL,
                код_топлива     INTEGER NOT NULL,
                количество      REAL    NOT NULL,
                CONSTRAINT fk_продажи_клиент
                    FOREIGN KEY (карт_счет) REFERENCES Клиенты(карт_счет)
                    ON DELETE RESTRICT ON UPDATE CASCADE,
                CONSTRAINT fk_продажи_азс
                    FOREIGN KEY (код_азс) REFERENCES АЗС(код_азс)
                    ON DELETE RESTRICT ON UPDATE CASCADE,
                CONSTRAINT fk_продажи_топливо
                    FOREIGN KEY (код_топлива) REFERENCES Топливо(код_топлива)
                    ON DELETE RESTRICT ON UPDATE CASCADE,
                CONSTRAINT chk_количество_положительное CHECK (количество > 0)
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_продажи_дата ON Продажи(дата_продажи);");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_продажи_клиент ON Продажи(карт_счет);");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_продажи_азс ON Продажи(код_азс);");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_продажи_топливо ON Продажи(код_топлива);");

        CreateUsersTable(conn, tr);

        CreateAuditTable(conn, tr);
    }

    private void CreateUsersTable(SqliteConnection conn, SqliteTransaction tr)
    {
        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Пользователи (
                id_пользователя INTEGER PRIMARY KEY AUTOINCREMENT,
                логин           TEXT    NOT NULL UNIQUE,
                пароль_хэш      TEXT    NOT NULL,
                роль            TEXT    NOT NULL DEFAULT 'Cashier' CHECK (роль IN ('Administrator', 'Cashier')),
                номер_кассира   INTEGER
            );");
    }

    private void CreateAuditTable(SqliteConnection conn, SqliteTransaction tr)
    {
        ExecuteNonQuery(conn, tr, @"
            CREATE TABLE IF NOT EXISTS Аудит (
                id_записи       INTEGER PRIMARY KEY AUTOINCREMENT,
                дата_время      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                пользователь    TEXT    NOT NULL,
                действие        TEXT    NOT NULL,
                детали          TEXT
            );");
        ExecuteNonQuery(conn, tr, @"CREATE INDEX IF NOT EXISTS idx_аудит_дата ON Аудит(дата_время);");
    }

    private void SeedAllData(SqliteConnection conn, SqliteTransaction tr)
    {
        ExecuteNonQuery(conn, tr, @"
            INSERT INTO Фирмы (название_фирмы, юридический_адрес, телефон) VALUES
            ('Лукойл', 'г. Москва, ул. Нефтяная 1', '8-495-123-45-67'),
            ('Роснефть', 'г. Москва, ул. Нефтяная 2', '8-495-234-56-78'),
            ('Газпромнефть', 'г. Санкт-Петербург, ул. Газпромовская 5', '8-812-345-67-89'),
            ('Татнефть', 'г. Казань, ул. Татарская 10', '8-843-456-78-90'),
            ('Башнефть', 'г. Уфа, ул. Нефтяников 15', '8-347-567-89-01');");

        ExecuteNonQuery(conn, tr, @"
            INSERT INTO АЗС (код_азс, название_фирмы, адрес_азс) VALUES
            (1, 'Лукойл', 'г. Москва, ул. Ленина 10'),
            (2, 'Лукойл', 'г. Москва, ул. Тверская 25'),
            (3, 'Роснефть', 'г. Санкт-Петербург, Невский пр. 50'),
            (4, 'Роснефть', 'г. Санкт-Петербург, ул. Садовая 15'),
            (5, 'Газпромнефть', 'г. Новосибирск, ул. Промышленная 3'),
            (6, 'Татнефть', 'г. Казань, ул. Техническая 8'),
            (7, 'Татнефть', 'г. Казань, ул. Кремлёвская 12'),
            (8, 'Башнефть', 'г. Уфа, ул. Октябрьская 20'),
            (9, 'Башнефть', 'г. Стерлитамак, ул. Нефтяная 5');");

        ExecuteNonQuery(conn, tr, @"
            INSERT INTO Топливо (код_топлива, вид_топлива, единица_измерения, цена_руб) VALUES
            (1, 'АИ-92', 'литр', 48.50),
            (2, 'АИ-95', 'литр', 55.30),
            (3, 'АИ-98', 'литр', 62.80),
            (4, 'ДТ (дизельное топливо)', 'литр', 54.90),
            (5, 'Газ (метан)', 'кг', 28.50),
            (6, 'Газ (пропан-бутан)', 'л', 32.00);");

        ExecuteNonQuery(conn, tr, @"
            INSERT INTO ФирмыТопливо (название_фирмы, код_топлива) VALUES
            ('Лукойл', 1), ('Лукойл', 2), ('Лукойл', 3),
            ('Роснефть', 1), ('Роснефть', 2), ('Роснефть', 4),
            ('Газпромнефть', 2), ('Газпромнефть', 4), ('Газпромнефть', 5),
            ('Татнефть', 1), ('Татнефть', 4), ('Татнефть', 6),
            ('Башнефть', 1), ('Башнефть', 3), ('Башнефть', 6);");

        ExecuteNonQuery(conn, tr, @"
            INSERT INTO Клиенты (карт_счет, фио, адрес, телефон) VALUES
            ('1000 0001 0000 0001', 'Иванов Иван Иванович', 'г. Москва, ул. Ленина 10', '8-495-111-22-33'),
            ('1000 0002 0000 0002', 'Петрова Анна Сергеевна', 'г. Санкт-Петербург, Невский пр. 25', '8-812-222-33-44'),
            ('1000 0003 0000 0003', 'Сидоров Виктор Петрович', 'г. Новосибирск, ул. Промышленная 3', '8-383-333-44-55'),
            ('1000 0004 0000 0004', 'Козлова Елена Николаевна', 'г. Екатеринбург, ул. Торговая 8', '8-343-444-55-66'),
            ('1000 0005 0000 0005', 'Михайлов Дмитрий Алексеевич', 'г. Казань, ул. Техническая 3', '8-843-555-66-77'),
            ('1000 0006 0000 0006', 'Соколова Мария Игоревна', 'г. Нижний Новгород, ул. Поставщиков 12', '8-831-666-77-88'),
            ('1000 0007 0000 0007', 'Попов Алексей Владимирович', 'г. Челябинск, ул. Южная 7', '8-351-777-88-99'),
            ('1000 0008 0000 0008', 'Новикова Ольга Александровна', 'г. Самара, ул. Заводская 15', '8-846-888-99-00'),
            ('1000 0009 0000 0009', 'Морозов Сергей Иванович', 'г. Архангельск, ул. Портовая 3', '8-818-999-00-11'),
            ('1000 0010 0000 0010', 'Васильева Татьяна Петровна', 'г. Ростов-на-Дону, ул. Донская 9', '8-863-000-11-22');");

        ExecuteNonQuery(conn, tr, @"
            INSERT INTO Продажи (дата_продажи, карт_счет, код_азс, код_топлива, количество) VALUES
            ('2025-06-01', '1000 0001 0000 0001', 1, 2, 45.5),
            ('2025-06-01', '1000 0002 0000 0002', 3, 1, 50.0),
            ('2025-06-02', '1000 0003 0000 0003', 5, 4, 60.0),
            ('2025-06-02', '1000 0004 0000 0004', 6, 4, 35.2),
            ('2025-06-03', '1000 0001 0000 0001', 2, 2, 48.0),
            ('2025-06-03', '1000 0005 0000 0005', 8, 1, 42.5),
            ('2025-06-04', '1000 0006 0000 0006', 7, 6, 30.0),
            ('2025-06-04', '1000 0002 0000 0002', 4, 2, 55.0),
            ('2025-06-05', '1000 0003 0000 0003', 1, 3, 40.0),
            ('2025-06-05', '1000 0007 0000 0007', 9, 3, 38.5),
            ('2025-06-06', '1000 0008 0000 0008', 2, 1, 65.0),
            ('2025-06-06', '1000 0004 0000 0004', 6, 4, 28.0),
            ('2025-06-07', '1000 0001 0000 0001', 1, 2, 52.0),
            ('2025-06-07', '1000 0005 0000 0005', 8, 6, 25.0),
            ('2025-06-08', '1000 0009 0000 0009', 5, 5, 20.0),
            ('2025-06-08', '1000 0010 0000 0010', 7, 1, 48.0),
            ('2025-06-09', '1000 0002 0000 0002', 3, 2, 47.5);");

        SeedUsers(conn, tr);
    }

    private void SeedUsers(SqliteConnection conn, SqliteTransaction tr)
    {
        InsertUser(conn, tr, "admin", "admin", "Administrator", null);

        InsertUser(conn, tr, "cashier1", "cashier1", "Cashier", 1);
        InsertUser(conn, tr, "cashier2", "cashier2", "Cashier", 2);
        InsertUser(conn, tr, "cashier3", "cashier3", "Cashier", 3);
        InsertUser(conn, tr, "cashier4", "cashier4", "Cashier", 4);
    }

    private void InsertUser(SqliteConnection conn, SqliteTransaction tr,
        string login, string password, string role, int? cashierId)
    {
        using var cmd = new SqliteCommand(@"
        INSERT INTO Пользователи (логин, пароль_хэш, роль, номер_кассира)
        VALUES (@login, @hash, @role, @cashierId)", conn, tr);

        cmd.Parameters.AddWithValue("@login", login);
        cmd.Parameters.AddWithValue("@hash", BCrypt.Net.BCrypt.HashPassword(password));
        cmd.Parameters.AddWithValue("@role", role);
        cmd.Parameters.AddWithValue("@cashierId", (object?)cashierId ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private void ExecuteNonQuery(SqliteConnection conn, SqliteTransaction tr, string sql)
    {
        using var cmd = new SqliteCommand(sql, conn, tr);
        cmd.ExecuteNonQuery();
    }

    #endregion

    #region === ПОЛЬЗОВАТЕЛИ ===

    public User? AuthenticateUser(string login, string password)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "SELECT id_пользователя, логин, пароль_хэш, роль, номер_кассира FROM Пользователи WHERE логин = @login",
            connection);
        cmd.Parameters.AddWithValue("@login", login);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var hash = reader.GetString(2);
        if (!BCrypt.Net.BCrypt.Verify(password, hash)) return null;

        return new User
        {
            UserId = reader.GetInt32(0),
            Login = reader.GetString(1),
            PasswordHash = hash,
            Role = Enum.Parse<UserRole>(reader.GetString(3)),
            CashierId = reader.IsDBNull(4) ? null : reader.GetInt32(4)
        };
    }

    public void RegisterUser(string login, string password, UserRole role, int? cashierId)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO Пользователи (логин, пароль_хэш, роль, номер_кассира) VALUES (@login, @hash, @role, @cashierId)",
            connection);
        cmd.Parameters.AddWithValue("@login", login);
        cmd.Parameters.AddWithValue("@hash", BCrypt.Net.BCrypt.HashPassword(password));
        cmd.Parameters.AddWithValue("@role", role.ToString());
        cmd.Parameters.AddWithValue("@cashierId", (object?)cashierId ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public List<User> GetAllUsers()
    {
        var users = new List<User>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "SELECT id_пользователя, логин, пароль_хэш, роль, номер_кассира FROM Пользователи ORDER BY id_пользователя",
            connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            users.Add(ReadUser(reader));
        }
        return users;
    }

    #endregion

    #region === АУДИТ ===

    public void LogAudit(string username, string action, string details)
    {
        try
        {
            using var connection = CreateConnection();
            connection.Open();
            using var cmd = new SqliteCommand(
                "INSERT INTO Аудит (пользователь, действие, детали) VALUES (@user, @action, @details)",
                connection);
            cmd.Parameters.AddWithValue("@user", username);
            cmd.Parameters.AddWithValue("@action", action);
            cmd.Parameters.AddWithValue("@details", details);
            cmd.ExecuteNonQuery();
        }
        catch {  }
    }

    public List<AuditLog> GetAuditLogs(int limit = 1000)
    {
        var logs = new List<AuditLog>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "SELECT id_записи, дата_время, пользователь, действие, детали FROM Аудит ORDER BY дата_время DESC LIMIT @limit",
            connection);
        cmd.Parameters.AddWithValue("@limit", limit);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            logs.Add(ReadAuditLog(reader));
        }
        return logs;
    }

    #endregion

    #region === CRUD: ФИРМЫ ===

    public List<Firm> GetAllFirms()
    {
        var firms = new List<Firm>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand("SELECT * FROM Фирмы ORDER BY название_фирмы", connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            firms.Add(ReadFirm(reader));
        }
        return firms;
    }

    public void AddFirm(Firm firm)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO Фирмы (название_фирмы, юридический_адрес, телефон) VALUES (@name, @address, @phone)", connection);
        cmd.Parameters.AddWithValue("@name", firm.FirmName);
        cmd.Parameters.AddWithValue("@address", firm.LegalAddress);
        cmd.Parameters.AddWithValue("@phone", firm.Phone);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлена фирма: {firm.FirmName}");
    }

    public void UpdateFirm(Firm firm)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "UPDATE Фирмы SET юридический_адрес = @address, телефон = @phone WHERE название_фирмы = @name",
            connection);
        cmd.Parameters.AddWithValue("@name", firm.FirmName);
        cmd.Parameters.AddWithValue("@address", firm.LegalAddress);
        cmd.Parameters.AddWithValue("@phone", firm.Phone);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "UPDATE", $"Обновлена фирма: {firm.FirmName}");
    }

    public void DeleteFirm(string firmName)
    {
        using var connection = CreateConnection();
        connection.Open();

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM АЗС WHERE название_фирмы = @name", connection))
        {
            checkCmd.Parameters.AddWithValue("@name", firmName);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить фирму: существуют связанные АЗС.");
        }

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM ФирмыТопливо WHERE название_фирмы = @name", connection))
        {
            checkCmd.Parameters.AddWithValue("@name", firmName);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить фирму: существуют связанные виды топлива.");
        }

        using var cmd = new SqliteCommand(
            "DELETE FROM Фирмы WHERE название_фирмы = @name", connection);
        cmd.Parameters.AddWithValue("@name", firmName);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удалена фирма: {firmName}");
    }

    #endregion

    #region === CRUD: АЗС ===

    public List<GasStation> GetAllGasStations()
    {
        var stations = new List<GasStation>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT a.код_азс, a.название_фирмы, a.адрес_азс, f.название_фирмы AS название_фирмы_display
            FROM АЗС a
            JOIN Фирмы f ON a.название_фирмы = f.название_фирмы
            ORDER BY a.код_азс", connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            stations.Add(ReadGasStation(reader));
        }
        return stations;
    }

    public void AddGasStation(GasStation station)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO АЗС (название_фирмы, адрес_азс) VALUES (@firm, @address)", connection);
        cmd.Parameters.AddWithValue("@firm", station.FirmName);
        cmd.Parameters.AddWithValue("@address", station.Address);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлена АЗС: {station.Address} ({station.FirmName})");
    }

    public void UpdateGasStation(GasStation station)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "UPDATE АЗС SET название_фирмы = @firm, адрес_азс = @address WHERE код_азс = @id",
            connection);
        cmd.Parameters.AddWithValue("@id", station.StationId);
        cmd.Parameters.AddWithValue("@firm", station.FirmName);
        cmd.Parameters.AddWithValue("@address", station.Address);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "UPDATE", $"Обновлена АЗС #{station.StationId}: {station.Address}");
    }

    public void DeleteGasStation(int stationId)
    {
        using var connection = CreateConnection();
        connection.Open();

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM Продажи WHERE код_азс = @id", connection))
        {
            checkCmd.Parameters.AddWithValue("@id", stationId);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить АЗС: существуют связанные продажи.");
        }

        using var cmd = new SqliteCommand(
            "DELETE FROM АЗС WHERE код_азс = @id", connection);
        cmd.Parameters.AddWithValue("@id", stationId);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удалена АЗС #{stationId}");
    }

    #endregion

    #region === CRUD: ТОПЛИВО ===

    public List<Fuel> GetAllFuels()
    {
        var fuels = new List<Fuel>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand("SELECT * FROM Топливо ORDER BY код_топлива", connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            fuels.Add(ReadFuel(reader));
        }
        return fuels;
    }

    public void AddFuel(Fuel fuel)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO Топливо (вид_топлива, единица_измерения, цена_руб) VALUES (@type, @unit, @price)", connection);
        cmd.Parameters.AddWithValue("@type", fuel.FuelType);
        cmd.Parameters.AddWithValue("@unit", fuel.Unit);
        cmd.Parameters.AddWithValue("@price", fuel.Price);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлен вид топлива: {fuel.FuelType}");
    }

    public void UpdateFuel(Fuel fuel)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "UPDATE Топливо SET вид_топлива = @type, единица_измерения = @unit, цена_руб = @price WHERE код_топлива = @id",
            connection);
        cmd.Parameters.AddWithValue("@id", fuel.FuelId);
        cmd.Parameters.AddWithValue("@type", fuel.FuelType);
        cmd.Parameters.AddWithValue("@unit", fuel.Unit);
        cmd.Parameters.AddWithValue("@price", fuel.Price);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "UPDATE", $"Обновлен вид топлива #{fuel.FuelId}: {fuel.FuelType}");
    }

    public void DeleteFuel(int fuelId)
    {
        using var connection = CreateConnection();
        connection.Open();

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM ФирмыТопливо WHERE код_топлива = @id", connection))
        {
            checkCmd.Parameters.AddWithValue("@id", fuelId);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить топливо: существуют связанные фирмы-поставщики.");
        }

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM Продажи WHERE код_топлива = @id", connection))
        {
            checkCmd.Parameters.AddWithValue("@id", fuelId);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить топливо: существуют связанные продажи.");
        }

        using var cmd = new SqliteCommand(
            "DELETE FROM Топливо WHERE код_топлива = @id", connection);
        cmd.Parameters.AddWithValue("@id", fuelId);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удален вид топлива #{fuelId}");
    }

    #endregion

    #region === CRUD: КЛИЕНТЫ ===

    public List<Client> GetAllClients()
    {
        var clients = new List<Client>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand("SELECT * FROM Клиенты ORDER BY фио", connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            clients.Add(ReadClient(reader));
        }
        return clients;
    }

    public void AddClient(Client client)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO Клиенты (карт_счет, фио, адрес, телефон) VALUES (@card, @name, @address, @phone)", connection);
        cmd.Parameters.AddWithValue("@card", client.CardNumber);
        cmd.Parameters.AddWithValue("@name", client.FullName);
        cmd.Parameters.AddWithValue("@address", client.Address);
        cmd.Parameters.AddWithValue("@phone", client.Phone);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлен клиент: {client.FullName} ({client.CardNumber})");
    }

    public void UpdateClient(Client client)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "UPDATE Клиенты SET фио = @name, адрес = @address, телефон = @phone WHERE карт_счет = @card",
            connection);
        cmd.Parameters.AddWithValue("@card", client.CardNumber);
        cmd.Parameters.AddWithValue("@name", client.FullName);
        cmd.Parameters.AddWithValue("@address", client.Address);
        cmd.Parameters.AddWithValue("@phone", client.Phone);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "UPDATE", $"Обновлен клиент: {client.FullName} ({client.CardNumber})");
    }

    public void DeleteClient(string cardNumber)
    {
        using var connection = CreateConnection();
        connection.Open();

        using (var checkCmd = new SqliteCommand(
            "SELECT COUNT(*) FROM Продажи WHERE карт_счет = @card", connection))
        {
            checkCmd.Parameters.AddWithValue("@card", cardNumber);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0)
                throw new InvalidOperationException("Нельзя удалить клиента: существуют связанные продажи.");
        }

        using var cmd = new SqliteCommand(
            "DELETE FROM Клиенты WHERE карт_счет = @card", connection);
        cmd.Parameters.AddWithValue("@card", cardNumber);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удален клиент: {cardNumber}");
    }

    #endregion

    #region === CRUD: ФИРМЫТОПЛИВО ===

    public List<FirmFuel> GetAllFirmFuels()
    {
        var firmFuels = new List<FirmFuel>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT ft.название_фирмы, ft.код_топлива, t.вид_топлива, t.единица_измерения, t.цена_руб
            FROM ФирмыТопливо ft
            JOIN Топливо t ON ft.код_топлива = t.код_топлива
            ORDER BY ft.название_фирмы, t.вид_топлива", connection);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            firmFuels.Add(ReadFirmFuel(reader));
        }
        return firmFuels;
    }

    public List<FirmFuel> GetFuelsByFirm(string firmName)
    {
        var firmFuels = new List<FirmFuel>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT ft.название_фирмы, ft.код_топлива, t.вид_топлива, t.единица_измерения, t.цена_руб
            FROM ФирмыТопливо ft
            JOIN Топливо t ON ft.код_топлива = t.код_топлива
            WHERE ft.название_фирмы = @firm
            ORDER BY t.вид_топлива", connection);
        cmd.Parameters.AddWithValue("@firm", firmName);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            firmFuels.Add(ReadFirmFuel(reader));
        }
        return firmFuels;
    }

    public List<Fuel> GetFuelsByStation(int stationId)
    {
        var fuels = new List<Fuel>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT t.код_топлива, t.вид_топлива, t.единица_измерения, t.цена_руб
            FROM Топливо t
            JOIN ФирмыТопливо ft ON t.код_топлива = ft.код_топлива
            JOIN АЗС а ON ft.название_фирмы = а.название_фирмы
            WHERE а.код_азс = @stationId
            ORDER BY t.вид_топлива", connection);
        cmd.Parameters.AddWithValue("@stationId", stationId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            fuels.Add(ReadFuel(reader));
        }
        return fuels;
    }

    public void AddFirmFuel(FirmFuel firmFuel)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "INSERT INTO ФирмыТопливо (название_фирмы, код_топлива) VALUES (@firm, @fuelId)", connection);
        cmd.Parameters.AddWithValue("@firm", firmFuel.FirmName);
        cmd.Parameters.AddWithValue("@fuelId", firmFuel.FuelId);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлена связь фирма-топливо: {firmFuel.FirmName} -> {firmFuel.FuelId}");
    }

    public void DeleteFirmFuel(string firmName, int fuelId)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "DELETE FROM ФирмыТопливо WHERE название_фирмы = @firm AND код_топлива = @fuelId", connection);
        cmd.Parameters.AddWithValue("@firm", firmName);
        cmd.Parameters.AddWithValue("@fuelId", fuelId);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удалена связь фирма-топливо: {firmName} -> {fuelId}");
    }

    #endregion

    #region === CRUD: ПРОДАЖИ ===

    public List<Sale> GetAllSales()
    {
        var sales = new List<Sale>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                п.id_продажи,
                п.дата_продажи,
                п.карт_счет,
                п.код_азс,
                п.код_топлива,
                п.количество,
                кл.фио AS фио_клиента,
                азс.адрес_азс,
                азс.название_фирмы AS название_фирмы_азс,
                т.вид_топлива,
                т.единица_измерения,
                т.цена_руб
            FROM Продажи п
            JOIN Клиенты кл ON п.карт_счет = кл.карт_счет
            JOIN АЗС азс ON п.код_азс = азс.код_азс
            JOIN Топливо т ON п.код_топлива = т.код_топлива
            ORDER BY п.дата_продажи DESC, п.id_продажи DESC", connection);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            sales.Add(ReadSale(reader));
        }
        return sales;
    }

    public void AddSale(Sale sale)
    {
        if (sale.SaleDate > DateTime.Now.Date)
            throw new ArgumentException("Дата продажи не может быть в будущем");

        if (sale.Quantity <= 0)
            throw new ArgumentException("Количество должно быть положительным");

        using var connection = CreateConnection();
        connection.Open();

        using (var checkCmd = new SqliteCommand(@"
            SELECT COUNT(*) 
            FROM АЗС a
            JOIN ФирмыТопливо ft ON a.название_фирмы = ft.название_фирмы
            WHERE a.код_азс = @stationId AND ft.код_топлива = @fuelId", connection))
        {
            checkCmd.Parameters.AddWithValue("@stationId", sale.StationId);
            checkCmd.Parameters.AddWithValue("@fuelId", sale.FuelId);
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count == 0)
                throw new InvalidOperationException("Выбранная АЗС не принадлежит фирме, поставляющей данный вид топлива.");
        }

        using var cmd = new SqliteCommand(@"
            INSERT INTO Продажи (дата_продажи, карт_счет, код_азс, код_топлива, количество)
            VALUES (@date, @card, @station, @fuel, @qty)", connection);

        cmd.Parameters.AddWithValue("@date", sale.SaleDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@card", sale.CardNumber);
        cmd.Parameters.AddWithValue("@station", sale.StationId);
        cmd.Parameters.AddWithValue("@fuel", sale.FuelId);
        cmd.Parameters.AddWithValue("@qty", sale.Quantity);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "INSERT", $"Добавлена продажа: клиент {sale.CardNumber}, АЗС #{sale.StationId}, топливо #{sale.FuelId}, кол-во {sale.Quantity}");
    }

    public void DeleteSale(int saleId)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(
            "DELETE FROM Продажи WHERE id_продажи = @id", connection);
        cmd.Parameters.AddWithValue("@id", saleId);
        cmd.ExecuteNonQuery();

        LogAudit("SYSTEM", "DELETE", $"Удалена продажа #{saleId}");
    }

    #endregion

    #region === ОТЧЁТЫ ===

    public DataTable GetFirmReport()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                f.название_фирмы AS 'Название фирмы',
                f.юридический_адрес AS 'Юридический адрес',
                f.телефон AS 'Телефон',
                COUNT(DISTINCT a.код_азс) AS 'Кол-во АЗС',
                COUNT(DISTINCT ft.код_топлива) AS 'Кол-во видов топлива',
                COALESCE(SUM(p.количество * t.цена_руб), 0) AS 'Общая выручка (руб.)'
            FROM Фирмы f
            LEFT JOIN АЗС a ON f.название_фирмы = a.название_фирмы
            LEFT JOIN ФирмыТопливо ft ON f.название_фирмы = ft.название_фирмы
            LEFT JOIN Продажи p ON a.код_азс = p.код_азс
            LEFT JOIN Топливо t ON p.код_топлива = t.код_топлива
            GROUP BY f.название_фирмы, f.юридический_адрес, f.телефон
            ORDER BY f.название_фирмы", connection);

        var dt = new DataTable();
        dt.Load(cmd.ExecuteReader());
        return dt;
    }

    public DataTable GetGasStationReport()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                a.адрес_азс AS 'Адрес АЗС',
                a.название_фирмы AS 'Фирма',
                COUNT(p.id_продажи) AS 'Кол-во продаж',
                COALESCE(SUM(p.количество), 0) AS 'Общий объем',
                COALESCE(SUM(p.количество * t.цена_руб), 0) AS 'Выручка (руб.)'
            FROM АЗС a
            LEFT JOIN Продажи p ON a.код_азс = p.код_азс
            LEFT JOIN Топливо t ON p.код_топлива = t.код_топлива
            GROUP BY a.код_азс, a.адрес_азс, a.название_фирмы
            ORDER BY a.адрес_азс", connection);

        var dt = new DataTable();
        dt.Load(cmd.ExecuteReader());
        return dt;
    }

    public DataTable GetFuelReport()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                t.вид_топлива AS 'Вид топлива',
                t.единица_измерения AS 'Единица',
                t.цена_руб AS 'Цена (руб.)',
                COALESCE(SUM(p.количество), 0) AS 'Общий объем',
                COALESCE(SUM(p.количество * t.цена_руб), 0) AS 'Выручка (руб.)'
            FROM Топливо t
            LEFT JOIN Продажи p ON t.код_топлива = p.код_топлива
            GROUP BY t.код_топлива, t.вид_топлива, t.единица_измерения, t.цена_руб
            ORDER BY t.вид_топлива", connection);

        var dt = new DataTable();
        dt.Load(cmd.ExecuteReader());
        return dt;
    }

    public DataTable GetClientReport()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                к.фио AS 'Ф.И.О.',
                к.адрес AS 'Адрес',
                к.телефон AS 'Телефон',
                COALESCE(SUM(p.количество), 0) AS 'Общий объем',
                COALESCE(SUM(p.количество * t.цена_руб), 0) AS 'Общая сумма (руб.)',
                MAX(p.дата_продажи) AS 'Последняя покупка'
            FROM Клиенты к
            LEFT JOIN Продажи p ON к.карт_счет = p.карт_счет
            LEFT JOIN Топливо t ON p.код_топлива = t.код_топлива
            GROUP BY к.карт_счет, к.фио, к.адрес, к.телефон
            ORDER BY к.фио", connection);

        var dt = new DataTable();
        dt.Load(cmd.ExecuteReader());
        return dt;
    }

    public DataTable GetInactiveClientsReport()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                карт_счет AS 'Карт-счет',
                фио AS 'Ф.И.О.',
                адрес AS 'Адрес',
                телефон AS 'Телефон'
            FROM Клиенты
            WHERE карт_счет NOT IN (SELECT DISTINCT карт_счет FROM Продажи)
            ORDER BY фио", connection);

        var dt = new DataTable();
        dt.Load(cmd.ExecuteReader());
        return dt;
    }

    #endregion

    #region === ГРАФИКИ ===

    public List<(string FuelType, double Volume)> GetFuelVolumeData()
    {
        var result = new List<(string, double)>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT t.вид_топлива, COALESCE(SUM(p.количество), 0) AS объем
            FROM Топливо t
            LEFT JOIN Продажи p ON t.код_топлива = p.код_топлива
            GROUP BY t.код_топлива, t.вид_топлива
            HAVING объем > 0
            ORDER BY объем DESC", connection);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add((reader.GetString(0), reader.GetDouble(1)));
        }
        return result;
    }

    public List<(string Station, double Revenue)> GetStationRevenueData()
    {
        var result = new List<(string, double)>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT a.адрес_азс, COALESCE(SUM(p.количество * t.цена_руб), 0) AS выручка
            FROM АЗС a
            LEFT JOIN Продажи p ON a.код_азс = p.код_азс
            LEFT JOIN Топливо t ON p.код_топлива = t.код_топлива
            GROUP BY a.код_азс, a.адрес_азс
            HAVING выручка > 0
            ORDER BY выручка DESC", connection);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add((reader.GetString(0), reader.GetDouble(1)));
        }
        return result;
    }

    public List<(DateTime Date, double Revenue)> GetDailySalesData()
    {
        var result = new List<(DateTime, double)>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT п.дата_продажи, SUM(п.количество * т.цена_руб) AS выручка
            FROM Продажи п
            JOIN Топливо т ON п.код_топлива = т.код_топлива
            GROUP BY п.дата_продажи
            ORDER BY п.дата_продажи", connection);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add((DateTime.Parse(reader.GetString(0)), reader.GetDouble(1)));
        }
        return result;
    }

    public List<(string Range, int Count)> GetAmountDistributionData()
    {
        var result = new List<(string, int)>();
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = new SqliteCommand(@"
            SELECT 
                CASE WHEN п.количество * т.цена_руб < 1000 THEN '0 - 1 000'
                     WHEN п.количество * т.цена_руб < 5000 THEN '1 000 - 5 000'
                     WHEN п.количество * т.цена_руб < 10000 THEN '5 000 - 10 000'
                     ELSE '10 000+'
                END AS диапазон,
                COUNT(*) AS количество
            FROM Продажи п
            JOIN Топливо т ON п.код_топлива = т.код_топлива
            GROUP BY диапазон
            ORDER BY MIN(п.количество * т.цена_руб)", connection);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add((reader.GetString(0), reader.GetInt32(1)));
        }
        return result;
    }

    #endregion

    #region === ИМПОРТ / ЭКСПОРТ ===

    public void ClearAllData()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            using (var cmd = new SqliteCommand("PRAGMA foreign_keys = OFF;", connection, transaction))
                cmd.ExecuteNonQuery();

            ExecuteNonQuery(connection, transaction, "DELETE FROM Продажи;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM ФирмыТопливо;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM Клиенты;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM АЗС;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM Топливо;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM Фирмы;");
            ExecuteNonQuery(connection, transaction, "DELETE FROM sqlite_sequence WHERE name IN ('АЗС', 'Топливо', 'Продажи');");

            using (var cmd = new SqliteCommand("PRAGMA foreign_keys = ON;", connection, transaction))
                cmd.ExecuteNonQuery();

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public void BulkImport(List<Firm> firms, List<GasStation> gasStations,
                           List<Fuel> fuels, List<FirmFuel> firmFuels,
                           List<Client> clients, List<Sale> sales)
    {
        using var connection = CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (var f in firms)
            {
                using var cmd = new SqliteCommand(
                    "INSERT OR REPLACE INTO Фирмы (название_фирмы, юридический_адрес, телефон) VALUES (@name, @address, @phone)", connection, transaction);
                cmd.Parameters.AddWithValue("@name", f.FirmName);
                cmd.Parameters.AddWithValue("@address", f.LegalAddress);
                cmd.Parameters.AddWithValue("@phone", f.Phone);
                cmd.ExecuteNonQuery();
            }

            foreach (var s in gasStations)
            {
                using var cmd = new SqliteCommand(
                    "INSERT OR REPLACE INTO АЗС (код_азс, название_фирмы, адрес_азс) VALUES (@id, @firm, @address)", connection, transaction);
                cmd.Parameters.AddWithValue("@id", s.StationId);
                cmd.Parameters.AddWithValue("@firm", s.FirmName);
                cmd.Parameters.AddWithValue("@address", s.Address);
                cmd.ExecuteNonQuery();
            }

            foreach (var f in fuels)
            {
                using var cmd = new SqliteCommand(
                    "INSERT OR REPLACE INTO Топливо (код_топлива, вид_топлива, единица_измерения, цена_руб) VALUES (@id, @type, @unit, @price)", connection, transaction);
                cmd.Parameters.AddWithValue("@id", f.FuelId);
                cmd.Parameters.AddWithValue("@type", f.FuelType);
                cmd.Parameters.AddWithValue("@unit", f.Unit);
                cmd.Parameters.AddWithValue("@price", f.Price);
                cmd.ExecuteNonQuery();
            }

            foreach (var ff in firmFuels)
            {
                using var cmd = new SqliteCommand(
                    "INSERT OR IGNORE INTO ФирмыТопливо (название_фирмы, код_топлива) VALUES (@firm, @fuelId)", connection, transaction);
                cmd.Parameters.AddWithValue("@firm", ff.FirmName);
                cmd.Parameters.AddWithValue("@fuelId", ff.FuelId);
                cmd.ExecuteNonQuery();
            }

            foreach (var c in clients)
            {
                using var cmd = new SqliteCommand(
                    "INSERT OR REPLACE INTO Клиенты (карт_счет, фио, адрес, телефон) VALUES (@card, @name, @address, @phone)", connection, transaction);
                cmd.Parameters.AddWithValue("@card", c.CardNumber);
                cmd.Parameters.AddWithValue("@name", c.FullName);
                cmd.Parameters.AddWithValue("@address", c.Address);
                cmd.Parameters.AddWithValue("@phone", c.Phone);
                cmd.ExecuteNonQuery();
            }

            foreach (var s in sales)
            {
                using var cmd = new SqliteCommand(@"
                    INSERT INTO Продажи (дата_продажи, карт_счет, код_азс, код_топлива, количество)
                    VALUES (@date, @card, @station, @fuel, @qty)", connection, transaction);
                cmd.Parameters.AddWithValue("@date", s.SaleDate.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@card", s.CardNumber);
                cmd.Parameters.AddWithValue("@station", s.StationId);
                cmd.Parameters.AddWithValue("@fuel", s.FuelId);
                cmd.Parameters.AddWithValue("@qty", s.Quantity);
                cmd.ExecuteNonQuery();
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    #endregion

    #region === ЧТЕНИЕ МОДЕЛЕЙ ===

    private Firm ReadFirm(SqliteDataReader reader) => new Firm
    {
        FirmName = reader.GetString(0),
        LegalAddress = reader.GetString(1),
        Phone = reader.GetString(2)
    };

    private GasStation ReadGasStation(SqliteDataReader reader) => new GasStation
    {
        StationId = reader.GetInt32(0),
        FirmName = reader.GetString(1),
        Address = reader.GetString(2),
        FirmNameDisplay = reader.IsDBNull(3) ? null : reader.GetString(3)
    };

    private Fuel ReadFuel(SqliteDataReader reader) => new Fuel
    {
        FuelId = reader.GetInt32(0),
        FuelType = reader.GetString(1),
        Unit = reader.GetString(2),
        Price = reader.GetDouble(3)
    };

    private Client ReadClient(SqliteDataReader reader) => new Client
    {
        CardNumber = reader.GetString(0),
        FullName = reader.GetString(1),
        Address = reader.GetString(2),
        Phone = reader.GetString(3)
    };

    private Sale ReadSale(SqliteDataReader reader) => new Sale
    {
        SaleId = reader.GetInt32(0),
        SaleDate = DateTime.Parse(reader.GetString(1)),
        CardNumber = reader.GetString(2),
        StationId = reader.GetInt32(3),
        FuelId = reader.GetInt32(4),
        Quantity = reader.GetDouble(5),
        ClientName = reader.IsDBNull(6) ? null : reader.GetString(6),
        StationAddress = reader.IsDBNull(7) ? null : reader.GetString(7),
        FirmName = reader.IsDBNull(8) ? null : reader.GetString(8),
        FuelType = reader.IsDBNull(9) ? null : reader.GetString(9),
        FuelUnit = reader.IsDBNull(10) ? null : reader.GetString(10),
        FuelPrice = reader.IsDBNull(11) ? 0 : reader.GetDouble(11)
    };

    private FirmFuel ReadFirmFuel(SqliteDataReader reader) => new FirmFuel
    {
        FirmName = reader.GetString(0),
        FuelId = reader.GetInt32(1),
        FuelType = reader.IsDBNull(2) ? null : reader.GetString(2),
        FuelUnit = reader.IsDBNull(3) ? null : reader.GetString(3),
        FuelPrice = reader.IsDBNull(4) ? 0 : reader.GetDouble(4)
    };

    private User ReadUser(SqliteDataReader reader) => new User
    {
        UserId = reader.GetInt32(0),
        Login = reader.GetString(1),
        PasswordHash = reader.GetString(2),
        Role = Enum.Parse<UserRole>(reader.GetString(3)),
        CashierId = reader.IsDBNull(4) ? null : reader.GetInt32(4)
    };

    private AuditLog ReadAuditLog(SqliteDataReader reader) => new AuditLog
    {
        LogId = reader.GetInt32(0),
        Timestamp = reader.GetDateTime(1),
        Username = reader.GetString(2),
        Action = reader.GetString(3),
        Details = reader.IsDBNull(4) ? "" : reader.GetString(4)
    };

    #endregion
}
