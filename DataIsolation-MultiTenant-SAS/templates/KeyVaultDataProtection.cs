// Production: IDataProtectionProvider backed by Azure Key Vault keys.
// Local dev fallback is implementor's choice — fail-closed by default.
// Package: Microsoft.AspNetCore.DataProtection.AzureKeyVault
using Microsoft.AspNetCore.DataProtection.AzureKeyVault;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

public static class KeyVaultDataProtectionExtensions
{
    public static IServiceCollection AddKeyVaultDataProtection(
        this IServiceCollection services,
        string vaultUrl,
        string keyName)
    {
        // Key Vault ring: keys stored in Key Vault, not on disk.
        // Requires Azure.Identity DefaultAzureCredential at runtime.
        services.AddDataProtection(options =>
        {
            options.SetDefaultKeyRing(new AzureKeyVaultKeyRing(vaultUrl, keyName));
        });
        return services;
    }
}
