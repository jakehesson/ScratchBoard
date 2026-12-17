using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using ScratchBoard.Api.Controllers;
using ScratchBoard.Engines;
using ScratchBoard.Managers;
using ScratchBoard.ResourceAccess;
using ScratchBoard.Resources;
using ScratchBoard.Utilities.Abstractions;

namespace ScratchBoard.UnitTests;

public sealed class ArchitectureTests
{
    private static readonly Assembly UtilitiesAssembly = typeof(IClock).Assembly;
    private static readonly Assembly ResourcesAssembly = typeof(ScratchItemEntity).Assembly;
    private static readonly Assembly ResourceAccessAssembly = typeof(IScratchItemAccess).Assembly;
    private static readonly Assembly EnginesAssembly = typeof(IScratchItemRulesEngine).Assembly;
    private static readonly Assembly ManagersAssembly = typeof(IScratchItemManager).Assembly;
    private static readonly Assembly ApiAssembly = typeof(ItemsController).Assembly;

    [Fact]
    public void Api_HasZeroReferencesTo_Engines_ResourceAccess_Resources_Or_EfCore()
    {
        var referencedNames = ApiAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("ScratchBoard.Managers", referencedNames);
        Assert.Contains("ScratchBoard.Utilities", referencedNames);

        Assert.DoesNotContain("ScratchBoard.Engines", referencedNames);
        Assert.DoesNotContain("ScratchBoard.ResourceAccess", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Resources", referencedNames);
        Assert.DoesNotContain(referencedNames, name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedNames, name =>
            name.StartsWith("Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ApiControllers_OnlyInject_ManagerInterfaces()
    {
        var controllerTypes = ApiAssembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .ToArray();

        Assert.NotEmpty(controllerTypes);

        foreach (var controller in controllerTypes)
        {
            foreach (var ctor in controller.GetConstructors())
            {
                foreach (var param in ctor.GetParameters())
                {
                    var paramAssembly = param.ParameterType.Assembly;
                    Assert.NotEqual(ResourceAccessAssembly, paramAssembly);
                    Assert.NotEqual(ResourcesAssembly, paramAssembly);
                    Assert.NotEqual(EnginesAssembly, paramAssembly);
                    Assert.False(
                        param.ParameterType.Namespace?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true,
                        $"Controller {controller.Name} must not inject EF Core type {param.ParameterType.Name}.");
                }
            }
        }
    }

    [Fact]
    public void Engines_NeverReferences_Managers_Api_Resources_Or_EfCore()
    {
        var referencedNames = EnginesAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain("ScratchBoard.Managers", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Api", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Resources", referencedNames);
        Assert.DoesNotContain(referencedNames, name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Managers_NeverReferences_Api_Or_Resources()
    {
        var referencedNames = ManagersAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain("ScratchBoard.Api", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Resources", referencedNames);
    }

    [Fact]
    public void ResourceAccess_NeverReferences_Engines_Managers_Or_Api()
    {
        var referencedNames = ResourceAccessAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain("ScratchBoard.Engines", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Managers", referencedNames);
        Assert.DoesNotContain("ScratchBoard.Api", referencedNames);

        var dbContextType = ResourceAccessAssembly.GetType("ScratchBoard.ResourceAccess.Persistence.ScratchBoardDbContext");
        Assert.NotNull(dbContextType);
        Assert.False(dbContextType!.IsPublic, "ScratchBoardDbContext must remain internal to ResourceAccess.");
    }

    [Fact]
    public void Utilities_HasZeroDomainOrFrameworkDependencies()
    {
        var referencedNames = UtilitiesAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToArray();

        Assert.DoesNotContain(referencedNames, name =>
            name.StartsWith("ScratchBoard.", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
    }
}
