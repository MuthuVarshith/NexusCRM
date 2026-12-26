using NexusCRM.API.Setup;
using Npgsql;

namespace NexusCRM.Tests.Unit;

public class HostedDemoTests
{
    [Fact]
    public void A_provider_address_becomes_a_direct_and_verified_connection()
    {
        var settings = HostedDemo.ParseDatabaseUrl(
            " postgresql://neondb_owner:p%40ss%3Aword@ep-calm-sea-123-pooler.eu-central-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require\n");

        Assert.Equal("ep-calm-sea-123.eu-central-1.aws.neon.tech", settings.Host);
        Assert.Equal(5432, settings.Port);
        Assert.Equal("neondb", settings.Database);
        Assert.Equal("neondb_owner", settings.Username);
        Assert.Equal("p@ss:word", settings.Password);
        Assert.Equal(SslMode.VerifyFull, settings.SslMode);
    }

    [Fact]
    public void A_local_address_can_name_its_port_and_skip_encryption()
    {
        var settings = HostedDemo.ParseDatabaseUrl("postgres://owner:secret@db:6543/crm?sslmode=disable");

        Assert.Equal((6543, SslMode.Disable), (settings.Port, settings.SslMode));
    }

    [Fact]
    public void A_name_on_the_private_network_is_encrypted_without_a_public_certificate()
    {
        var settings = HostedDemo.ParseDatabaseUrl("postgresql://owner:secret@dpg-abc123-a/nexuscrm");

        Assert.Equal(("dpg-abc123-a", 5432, SslMode.Require), (settings.Host, settings.Port, settings.SslMode));
    }

    [Theory]
    [InlineData("Host=db;Username=owner")]
    [InlineData("https://owner:secret@db/crm")]
    [InlineData("postgresql://owner@db/crm")]
    public void Anything_else_is_refused_without_repeating_it(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => HostedDemo.ParseDatabaseUrl(value));

        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }
}
