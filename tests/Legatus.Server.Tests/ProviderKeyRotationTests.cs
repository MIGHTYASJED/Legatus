using Legatus.Server.Ai;
using Xunit;

namespace Legatus.Server.Tests;

public sealed class ProviderKeyRotationTests
{
    [Fact]
    public void AppendingKeysPreservesDistinctKeysAndIgnoresDuplicateFingerprints()
    {
        var keys = new List<StoredProviderKey>();
        var first = new StoredProviderKey(1, "first-key", "fingerprint-1", "firs...-key", DateTime.UtcNow);
        var second = new StoredProviderKey(2, "second-key", "fingerprint-2", "seco...-key", DateTime.UtcNow);
        var duplicate = new StoredProviderKey(3, "first-key", "fingerprint-1", "firs...-key", DateTime.UtcNow);

        Assert.True(ProviderKeyVault.AppendKey(keys, first));
        Assert.True(ProviderKeyVault.AppendKey(keys, second));
        Assert.False(ProviderKeyVault.AppendKey(keys, duplicate));

        Assert.Collection(keys,
            key => Assert.Equal(first.KeyId, key.KeyId),
            key => Assert.Equal(second.KeyId, key.KeyId));
    }

    [Fact]
    public void SingleKeyValidationRejectsWhitespaceAndCommaLists()
    {
        Assert.True(ProviderKeyVault.IsValidSingleKey("AIza1234567890"));
        Assert.False(ProviderKeyVault.IsValidSingleKey(" AIza1234567890"));
        Assert.False(ProviderKeyVault.IsValidSingleKey("AIza1234567890 "));
        Assert.False(ProviderKeyVault.IsValidSingleKey("first,second"));
        Assert.False(ProviderKeyVault.IsValidSingleKey("first\nsecond"));
    }

    [Fact]
    public async Task KeyRotationRetriesWithTheNextKeyAfterTheFirstKeyFails()
    {
        var keys = new[]
        {
            new StoredProviderKey(1, "first-key", "fingerprint-1", "firs...-key", DateTime.UtcNow),
            new StoredProviderKey(2, "second-key", "fingerprint-2", "seco...-key", DateTime.UtcNow),
        };
        var attempted = new List<int>();

        bool succeeded = await AiGateway.TryKeysAsync(keys, 0, async key =>
        {
            attempted.Add(key.KeyId);
            try
            {
                if (key.KeyId == 1)
                {
                    throw new AiProviderException(429, "Rate limited.");
                }
                await Task.Yield();
                return true;
            }
            catch (AiProviderException)
            {
                return false;
            }
        });

        Assert.True(succeeded);
        Assert.Equal([1, 2], attempted);
    }
}
