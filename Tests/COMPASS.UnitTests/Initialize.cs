using Autofac;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.IO;

namespace COMPASS.UnitTests;

/// <summary>
/// Domain code such as <see cref="COMPASS.Common.Domain.FileSnapshot"/> resolves services through
/// <see cref="ServiceResolver"/>. Without a container per assembly, tests only pass when a fixture that
/// happens to initialize one runs first.
/// </summary>
[SetUpFixture]
public class Initialize
{
    [OneTimeSetUp]
    public void Init()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<PathResolver>().As<IPathResolver>().SingleInstance();
        ServiceResolver.Initialize(builder.Build());
    }
}
