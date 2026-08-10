using InspireAlways.Membership.Application;
using InspireAlways.Membership.Domain;
using Npgsql;
using MembershipRecord = InspireAlways.Membership.Domain.Membership;

namespace InspireAlways.Membership.Infrastructure.Persistence;

public sealed class PostgresMembershipRepository(NpgsqlDataSource dataSource) : IMembershipRepository
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS memberships (
                id uuid PRIMARY KEY,
                subscriber_id uuid NOT NULL,
                creator_id uuid NOT NULL,
                tier_id uuid NOT NULL,
                tier_name varchar(80) NOT NULL,
                monthly_price_minor bigint NOT NULL,
                currency char(3) NOT NULL,
                status smallint NOT NULL,
                created_at timestamptz NOT NULL,
                activated_at timestamptz NULL,
                CONSTRAINT ck_memberships_price_nonnegative CHECK (monthly_price_minor >= 0)
            );

            CREATE UNIQUE INDEX IF NOT EXISTS ux_memberships_subscriber_creator_current
                ON memberships (subscriber_id, creator_id)
                WHERE status IN (0, 1);

            CREATE INDEX IF NOT EXISTS ix_memberships_creator_status
                ON memberships (creator_id, status, created_at);
            """;

        try
        {
            await using var command = dataSource.CreateCommand(sql);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (NpgsqlException exception)
        {
            throw new MembershipPersistenceException("Could not initialize the Membership database.", exception);
        }
    }

    public async Task<(MembershipRecord Membership, bool Created)> CreateOrGetAsync(
        MembershipRecord membership,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO memberships (
                id, subscriber_id, creator_id, tier_id, tier_name, monthly_price_minor,
                currency, status, created_at, activated_at)
            VALUES (
                @id, @subscriber_id, @creator_id, @tier_id, @tier_name, @monthly_price_minor,
                @currency, @status, @created_at, @activated_at)
            ON CONFLICT (subscriber_id, creator_id) WHERE status IN (0, 1) DO NOTHING
            RETURNING
                id, subscriber_id, creator_id, tier_id, tier_name, monthly_price_minor,
                currency, status, created_at, activated_at;
            """;
        const string currentSql = """
            SELECT
                id, subscriber_id, creator_id, tier_id, tier_name, monthly_price_minor,
                currency, status, created_at, activated_at
            FROM memberships
            WHERE subscriber_id = @subscriber_id
                AND creator_id = @creator_id
                AND status IN (0, 1)
            LIMIT 1;
            """;

        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using (var insert = new NpgsqlCommand(insertSql, connection))
            {
                AddMembershipParameters(insert, membership);
                await using var reader = await insert.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    return (ReadMembership(reader), true);
                }
            }

            await using var current = new NpgsqlCommand(currentSql, connection);
            current.Parameters.AddWithValue("subscriber_id", membership.SubscriberId);
            current.Parameters.AddWithValue("creator_id", membership.CreatorId);
            await using var currentReader = await current.ExecuteReaderAsync(cancellationToken);
            return await currentReader.ReadAsync(cancellationToken)
                ? (ReadMembership(currentReader), false)
                : throw new MembershipPersistenceException("Could not create or find the membership.");
        }
        catch (NpgsqlException exception)
        {
            throw new MembershipPersistenceException("Could not create the membership.", exception);
        }
    }

    private static MembershipRecord ReadMembership(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        reader.GetGuid(1),
        reader.GetGuid(2),
        reader.GetGuid(3),
        reader.GetString(4),
        reader.GetInt64(5),
        reader.GetString(6).Trim(),
        (MembershipStatus)reader.GetInt16(7),
        AsUtcOffset(reader.GetDateTime(8)),
        reader.IsDBNull(9) ? null : AsUtcOffset(reader.GetDateTime(9)));

    private static void AddMembershipParameters(
        NpgsqlCommand command,
        MembershipRecord membership)
    {
        command.Parameters.AddWithValue("id", membership.Id);
        command.Parameters.AddWithValue("subscriber_id", membership.SubscriberId);
        command.Parameters.AddWithValue("creator_id", membership.CreatorId);
        command.Parameters.AddWithValue("tier_id", membership.TierId);
        command.Parameters.AddWithValue("tier_name", membership.TierName);
        command.Parameters.AddWithValue("monthly_price_minor", membership.MonthlyPriceMinor);
        command.Parameters.AddWithValue("currency", membership.Currency);
        command.Parameters.AddWithValue("status", (short)membership.Status);
        command.Parameters.AddWithValue("created_at", membership.CreatedAt.UtcDateTime);
        command.Parameters.AddWithValue(
            "activated_at",
            membership.ActivatedAt is null ? DBNull.Value : membership.ActivatedAt.Value.UtcDateTime);
    }

    private static DateTimeOffset AsUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
