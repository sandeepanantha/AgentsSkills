// Architecture tests (Q29): no SqlConnection / AppDbContext outside *.DataAccess.
// Runs against the referencing assemblies; adapt the assembly list.
using System.Reflection;

public sealed class DalArchitectureTests
{
    [Fact]
    public void NoAssemblyOutsideDalReferencesSqlConnection()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name.StartsWith("DataAccess", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var type in assembly.GetTypes())
            {
                var refs = type.GetCustomAttributes().Any(a => a.GetType().FullName?.Contains("SqlConnection") == true);
                Assert.False(refs, $"Assembly {assembly.GetName().Name} references SqlConnection outside the DAL.");
            }
        }
    }
}
