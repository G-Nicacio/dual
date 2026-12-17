using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Infrastructure;

public sealed class AccountStore(NpgsqlDataSource source, IPasswordHasher<UserIdentity> hasher, TimeProvider clock)
{
    private readonly string dummyHash = hasher.HashPassword(new(Guid.Empty, "", ""), Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public async Task<UserIdentity> Provision(string email, string name, string password, CancellationToken ct = default)
    {
        if (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || name.Length is < 1 or > 100 || password.Length is < 12 or > 128)
            throw new ArgumentException("Use e-mail válido, nome até 100 caracteres e senha de 12 a 128 caracteres.");
        var user = new UserIdentity(Guid.NewGuid(), address.Address.ToLowerInvariant(), name);
        await using var command = source.CreateCommand("INSERT INTO app_users(id,email,display_name,password_hash) VALUES ($1,$2,$3,$4) ON CONFLICT(email) DO NOTHING RETURNING id");
        command.Parameters.AddWithValue(user.Id); command.Parameters.AddWithValue(user.Email);
        command.Parameters.AddWithValue(user.DisplayName); command.Parameters.AddWithValue(hasher.HashPassword(user, password));
        await command.ExecuteScalarAsync(ct);
        await using var read = source.CreateCommand("SELECT id,display_name FROM app_users WHERE email=$1");
        read.Parameters.AddWithValue(user.Email);
        await using var rows = await read.ExecuteReaderAsync(ct); await rows.ReadAsync(ct);
        return user with { Id = rows.GetGuid(0), DisplayName = rows.GetString(1) };
    }

    public async Task<(UserIdentity User, string Session)?> Login(string email, string password, CancellationToken ct)
    {
        if (email.Length > 254 || password.Length > 128) return null;
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        await using var find = new NpgsqlCommand("SELECT id,display_name,password_hash,failed_attempts,locked_until,active FROM app_users WHERE email=$1 FOR UPDATE", connection, tx);
        find.Parameters.AddWithValue(email.Trim().ToLowerInvariant());
        UserIdentity? user = null; string hash = dummyHash; int failures = 0; bool active = false; DateTimeOffset? locked = null;
        await using (var row = await find.ExecuteReaderAsync(ct))
        {
            if (await row.ReadAsync(ct))
            {
                user = new(row.GetGuid(0), email.Trim().ToLowerInvariant(), row.GetString(1)); hash = row.GetString(2);
                failures = row.GetInt32(3); locked = row.IsDBNull(4) ? null : row.GetFieldValue<DateTimeOffset>(4); active = row.GetBoolean(5);
            }
        }
        var verified = hasher.VerifyHashedPassword(user ?? new(Guid.Empty, "", ""), hash, password) != PasswordVerificationResult.Failed;
        var now = clock.GetUtcNow();
        if (user is null || !active || locked > now) return null;
        if (!verified)
        {
            await using var fail = new NpgsqlCommand("UPDATE app_users SET failed_attempts=$2,locked_until=$3 WHERE id=$1", connection, tx);
            fail.Parameters.AddWithValue(user.Id); fail.Parameters.AddWithValue(failures + 1);
            fail.Parameters.AddWithValue(failures + 1 >= 5 ? now.AddMinutes(1) : (object)DBNull.Value);
            await fail.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return null;
        }
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var success = new NpgsqlCommand("UPDATE app_users SET failed_attempts=0,locked_until=NULL WHERE id=@id; INSERT INTO app_sessions VALUES (@hash,@id,@expires)", connection, tx);
        success.Parameters.AddWithValue("id", user.Id); success.Parameters.AddWithValue("hash", Hash(token)); success.Parameters.AddWithValue("expires", now.AddHours(8));
        await success.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct);
        return (user, token);
    }

    public async Task<UserIdentity?> Session(string token, CancellationToken ct = default)
    {
        await using var command = source.CreateCommand("SELECT u.id,u.email,u.display_name FROM app_sessions s JOIN app_users u ON u.id=s.user_id WHERE s.token_hash=$1 AND s.expires_at>$2 AND u.active");
        command.Parameters.AddWithValue(Hash(token)); command.Parameters.AddWithValue(clock.GetUtcNow());
        await using var row = await command.ExecuteReaderAsync(ct);
        return await row.ReadAsync(ct) ? new(row.GetGuid(0), row.GetString(1), row.GetString(2)) : null;
    }
    public async Task Logout(string token, CancellationToken ct)
    {
        await using var command = source.CreateCommand("DELETE FROM app_sessions WHERE token_hash=$1");
        command.Parameters.AddWithValue(Hash(token)); await command.ExecuteNonQueryAsync(ct);
    }
}
