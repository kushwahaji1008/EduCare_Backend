using Microsoft.Extensions.Configuration;
using Npgsql;

namespace EduCare.BuildingBlocks.Persistence;

/// <summary>
/// Resolves separate PostgreSQL connection sources for Docker vs. MonsterASP.NET hosting modes
/// and converts standard <c>postgresql://</c> / <c>postgres://</c> URIs into Npgsql key-value
/// connection strings so the same build runs on both Docker and direct IIS/MonsterASP.NET hosting.
/// </summary>
public static class PostgresConnectionStringResolver
{
    public const string HostingModeEnvKey = "EDUCARE_HOSTING_MODE";
    public const string DockerMode = "Docker";
    public const string MonsterAspMode = "MonsterAsp";

    public const string MonsterAspDbUriEnvKey = "EDUCARE_MONSTERASP_DB_URI";
    public const string MonsterAspMigrationsUriEnvKey = "EDUCARE_MONSTERASP_MIGRATIONS_URI";
    public const string DockerDbUriEnvKey = "EDUCARE_DOCKER_DB_URI";
    public const string DockerMigrationsUriEnvKey = "EDUCARE_DOCKER_MIGRATIONS_URI";

    public static string ResolveHostingMode(IConfiguration configuration, string? environmentName = null)
    {
        string? explicitMode = configuration[HostingModeEnvKey] ?? configuration["HostingMode"];
        if (!string.IsNullOrWhiteSpace(explicitMode))
        {
            return explicitMode.Trim();
        }

        if (string.Equals(environmentName, MonsterAspMode, StringComparison.OrdinalIgnoreCase))
        {
            return MonsterAspMode;
        }

        return DockerMode;
    }

    /// <summary>
    /// Converts a <c>postgres://</c> or <c>postgresql://</c> URI into an Npgsql key-value string.
    /// Existing key-value Npgsql strings pass through unchanged.
    /// Supported query params: sslmode, trust_server_certificate, pooling, max_pool_size,
    /// min_pool_size, max_auto_prepare, no_reset_on_close, include_error_detail.
    /// </summary>
    public static string NormalizeToNpgsql(string rawConnectionStringOrUri)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionStringOrUri))
        {
            throw new InvalidOperationException("PostgreSQL connection string or URI must not be empty.");
        }

        string trimmed = rawConnectionStringOrUri.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            throw new InvalidOperationException("Invalid PostgreSQL URI format.");
        }

        string database = uri.AbsolutePath.Trim('/');
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("PostgreSQL URI is missing a database name.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(database),
            IncludeErrorDetail = false
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            int sep = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
            if (sep >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..sep]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(sep + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        string query = uri.Query.TrimStart('?');
        if (!string.IsNullOrEmpty(query))
        {
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=', StringComparison.Ordinal);
                if (eq <= 0)
                {
                    continue;
                }

                string key = Uri.UnescapeDataString(pair[..eq]).Trim().ToLowerInvariant();
                string value = Uri.UnescapeDataString(pair[(eq + 1)..]).Trim();

                switch (key)
                {
                    case "sslmode":
                        builder.SslMode = ParseSslMode(value);
                        break;
                    case "trust_server_certificate":
                    case "trustservercertificate":
                        if (bool.TryParse(value, out bool trust))
                        {
                            // Npgsql 10 uses SslMode + RootCertificate; keep explicit sslmode intact
                            _ = trust;
                        }

                        break;
                    case "pooling":
                        if (bool.TryParse(value, out bool pooling))
                        {
                            builder.Pooling = pooling;
                        }

                        break;
                    case "max_pool_size":
                    case "maxpoolsize":
                        if (int.TryParse(value, out int maxPool) && maxPool > 0)
                        {
                            builder.MaxPoolSize = maxPool;
                        }

                        break;
                    case "min_pool_size":
                    case "minpoolsize":
                        if (int.TryParse(value, out int minPool) && minPool >= 0)
                        {
                            builder.MinPoolSize = minPool;
                        }

                        break;
                    case "max_auto_prepare":
                    case "maxautoprepare":
                        if (int.TryParse(value, out int maxAutoPrepare) && maxAutoPrepare >= 0)
                        {
                            builder.MaxAutoPrepare = maxAutoPrepare;
                        }

                        break;
                    case "no_reset_on_close":
                    case "noresetonclose":
                        if (bool.TryParse(value, out bool noReset))
                        {
                            builder.NoResetOnClose = noReset;
                        }

                        break;
                    case "pgbouncer":
                        if (bool.TryParse(value, out bool pgBouncer) && pgBouncer)
                        {
                            builder.MaxAutoPrepare = 0;
                            builder.NoResetOnClose = true;
                        }

                        break;
                    case "include_error_detail":
                        if (bool.TryParse(value, out bool includeDetail))
                        {
                            builder.IncludeErrorDetail = includeDetail;
                        }

                        break;
                }
            }
        }

        return builder.ConnectionString;
    }

    public static string? ResolveDefaultConnectionString(IConfiguration configuration, string hostingMode)
    {
        string? raw = string.Equals(hostingMode, MonsterAspMode, StringComparison.OrdinalIgnoreCase)
            ? FirstNonEmpty(
                configuration[MonsterAspDbUriEnvKey],
                configuration.GetConnectionString("MonsterAsp"),
                configuration.GetConnectionString("Default"))
            : FirstNonEmpty(
                configuration[DockerDbUriEnvKey],
                configuration.GetConnectionString("Docker"),
                configuration.GetConnectionString("Default"));

        return string.IsNullOrWhiteSpace(raw) ? null : NormalizeToNpgsql(raw);
    }

    public static string? ResolveMigrationsConnectionString(IConfiguration configuration, string hostingMode)
    {
        string? raw = string.Equals(hostingMode, MonsterAspMode, StringComparison.OrdinalIgnoreCase)
            ? FirstNonEmpty(
                configuration[MonsterAspMigrationsUriEnvKey],
                configuration.GetConnectionString("MonsterAspMigrations"),
                configuration.GetConnectionString("Migrations"),
                configuration["EDUCARE_MIGRATIONS_CONNECTION"])
            : FirstNonEmpty(
                configuration[DockerMigrationsUriEnvKey],
                configuration.GetConnectionString("DockerMigrations"),
                configuration.GetConnectionString("Migrations"),
                configuration["EDUCARE_MIGRATIONS_CONNECTION"]);

        return string.IsNullOrWhiteSpace(raw) ? null : NormalizeToNpgsql(raw);
    }

    /// <summary>
    /// Normalizes separate Docker vs. MonsterASP.NET PostgreSQL URIs into
    /// <c>ConnectionStrings:Default</c> and <c>ConnectionStrings:Migrations</c> so all 15 modules
    /// and EF migrations work identically without code changes.
    /// </summary>
    public static void ApplyEduCareDatabaseConfiguration(
        this IConfigurationBuilder configurationBuilder,
        IConfiguration currentConfiguration,
        string? environmentName = null)
    {
        string mode = ResolveHostingMode(currentConfiguration, environmentName);
        var overrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [HostingModeEnvKey] = mode
        };

        string? runtimeCs = ResolveDefaultConnectionString(currentConfiguration, mode);
        if (!string.IsNullOrWhiteSpace(runtimeCs))
        {
            overrides["ConnectionStrings:Default"] = runtimeCs;
        }

        string? migrationsCs = ResolveMigrationsConnectionString(currentConfiguration, mode);
        if (!string.IsNullOrWhiteSpace(migrationsCs))
        {
            overrides["ConnectionStrings:Migrations"] = migrationsCs;
        }

        configurationBuilder.AddInMemoryCollection(overrides);
    }

    private static string? FirstNonEmpty(params string?[] candidates) =>
        candidates.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static SslMode ParseSslMode(string value) => value.ToLowerInvariant() switch
    {
        "disable" => SslMode.Disable,
        "allow" => SslMode.Allow,
        "prefer" => SslMode.Prefer,
        "require" => SslMode.Require,
        "verify-ca" or "verifyca" => SslMode.VerifyCA,
        "verify-full" or "verifyfull" => SslMode.VerifyFull,
        _ => throw new InvalidOperationException($"Unsupported PostgreSQL sslmode value '{value}'.")
    };
}
