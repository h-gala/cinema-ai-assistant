using System.Security.Claims;
using System.Security.Cryptography;
using CinemaAgent.Core;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace CinemaAgent.Api;

public record Credentials(string Email, string Password);
public record ProfileDto(
    string Name, DateOnly BirthDate, string City, string[] Liked, string[] Excluded,
    bool SubtitlesOnly, string? Network, string PreferredTime, string Description);
public record NewGroup(string Name);
public record JoinGroup(string InviteCode);

public static class Accounts
{
    private static readonly PasswordHasher<string> Hasher = new();

    private const string Schema = """
        create table if not exists users (
            id uuid primary key,
            email text not null unique,
            password_hash text not null);
        create table if not exists profiles (
            user_id uuid primary key references users on delete cascade,
            name text not null, birth_date date not null, city text not null,
            liked text[] not null, excluded text[] not null,
            subtitles_only boolean not null, network text,
            preferred_time text not null, description text not null);
        create table if not exists groups (
            id uuid primary key, name text not null, invite_code text not null unique);
        create table if not exists group_members (
            group_id uuid references groups on delete cascade,
            user_id uuid references users on delete cascade,
            primary key (group_id, user_id));
        """;

    public static async Task InitDbAsync(NpgsqlDataSource db)
    {
        await using var cmd = db.CreateCommand(Schema);
        await cmd.ExecuteNonQueryAsync();
    }

    private static NpgsqlCommand Sql(NpgsqlDataSource db, string sql, params object?[] values)
    {
        var cmd = db.CreateCommand(sql);
        foreach (var value in values)
            cmd.Parameters.Add(new NpgsqlParameter { Value = value ?? DBNull.Value });
        return cmd;
    }

    private static Guid Id(ClaimsPrincipal u) =>
        Guid.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static void MapAccounts(this WebApplication app)
    {
        var auth = app.MapGroup("/auth").RequireRateLimiting("auth");

        auth.MapPost("/register", async (Credentials c, NpgsqlDataSource db) =>
        {
            var email = c.Email?.Trim().ToLowerInvariant() ?? "";
            if (!email.Contains('@') || c.Password is not { Length: >= 8 })
                return Results.BadRequest("Podaj e-mail i hasło (min. 8 znaków).");

            await using var cmd = Sql(db, "insert into users values ($1, $2, $3)",
                Guid.NewGuid(), email, Hasher.HashPassword(email, c.Password));
            try { await cmd.ExecuteNonQueryAsync(); }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
            { return Results.Conflict("Konto już istnieje."); }
            return Results.Ok();
        });

        auth.MapPost("/login", async (Credentials c, NpgsqlDataSource db) =>
        {
            var email = c.Email?.Trim().ToLowerInvariant() ?? "";
            await using var cmd = Sql(db, "select id, password_hash from users where email = $1", email);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync() || Hasher.VerifyHashedPassword(
                    email, r.GetString(1), c.Password ?? "") == PasswordVerificationResult.Failed)
                return Results.Unauthorized();

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, r.GetGuid(0).ToString())],
                BearerTokenDefaults.AuthenticationScheme);
            return Results.SignIn(new ClaimsPrincipal(identity),
                authenticationScheme: BearerTokenDefaults.AuthenticationScheme);
        });

        var api = app.MapGroup("").RequireAuthorization();

        api.MapGet("/me/profile", async (ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            await using var cmd = Sql(db, """
                select name, birth_date, city, liked, excluded, subtitles_only,
                       network, preferred_time, description
                from profiles where user_id = $1
                """, Id(u));
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return Results.NotFound();
            return Results.Ok(new ProfileDto(
                r.GetString(0), r.GetFieldValue<DateOnly>(1), r.GetString(2),
                r.GetFieldValue<string[]>(3), r.GetFieldValue<string[]>(4), r.GetBoolean(5),
                r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.GetString(8)));
        });

        api.MapPut("/me/profile", async (ProfileDto p, ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.BirthDate == default)
                return Results.BadRequest("Wymagane: name i birthDate.");

            await using var cmd = Sql(db, """
                insert into profiles values ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10)
                on conflict (user_id) do update set
                    name = excluded.name, birth_date = excluded.birth_date, city = excluded.city,
                    liked = excluded.liked, excluded = excluded.excluded,
                    subtitles_only = excluded.subtitles_only, network = excluded.network,
                    preferred_time = excluded.preferred_time, description = excluded.description
                """,
                Id(u), p.Name, p.BirthDate, p.City ?? "", p.Liked ?? [], p.Excluded ?? [],
                p.SubtitlesOnly, p.Network, p.PreferredTime ?? "evening", p.Description ?? "");
            await cmd.ExecuteNonQueryAsync();
            return Results.NoContent();
        });

        api.MapGet("/groups", async (ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            await using var cmd = Sql(db, """
                select g.id, g.name, g.invite_code
                from groups g join group_members m on m.group_id = g.id
                where m.user_id = $1 order by g.name
                """, Id(u));
            await using var r = await cmd.ExecuteReaderAsync();
            var groups = new List<object>();
            while (await r.ReadAsync())
                groups.Add(new { id = r.GetGuid(0), name = r.GetString(1), inviteCode = r.GetString(2) });
            return Results.Ok(groups);
        });

        api.MapPost("/groups", async (NewGroup g, ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            var id = Guid.NewGuid();
            var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            await using var cmd = Sql(db, """
                with g as (insert into groups values ($1, $2, $3) returning id)
                insert into group_members select id, $4 from g
                """, id, g.Name, code, Id(u));
            await cmd.ExecuteNonQueryAsync();
            return Results.Ok(new { id, g.Name, inviteCode = code });
        });

        api.MapPost("/groups/join", async (JoinGroup j, ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            await using var cmd = Sql(db, """
                insert into group_members select id, $2 from groups where invite_code = $1
                on conflict (group_id, user_id) do update set user_id = excluded.user_id
                returning group_id
                """, j.InviteCode ?? "", Id(u));
            return await cmd.ExecuteScalarAsync() is Guid id
                ? Results.Ok(new { id })
                : Results.NotFound();
        });

        api.MapGet("/groups/{groupId:guid}/profile",
            async (Guid groupId, ClaimsPrincipal u, NpgsqlDataSource db) =>
        {
            await using var check = Sql(db,
                "select 1 from group_members where group_id = $1 and user_id = $2", groupId, Id(u));
            if (await check.ExecuteScalarAsync() is null) return Results.NotFound();

            await using var cmd = Sql(db, """
                select p.liked, p.excluded, p.subtitles_only,
                       date_part('year', age(p.birth_date))::int, p.city
                from group_members m join profiles p on p.user_id = m.user_id
                where m.group_id = $1
                """, groupId);
            await using var r = await cmd.ExecuteReaderAsync();
            var members = new List<UserPreferences>();
            while (await r.ReadAsync())
                members.Add(new UserPreferences(
                    r.GetFieldValue<string[]>(0), r.GetFieldValue<string[]>(1),
                    r.GetBoolean(2), r.GetInt32(3), r.GetString(4)));

            return members.Count == 0
                ? Results.NoContent()
                : Results.Ok(GroupProfile.From(members));
        });
    }
}