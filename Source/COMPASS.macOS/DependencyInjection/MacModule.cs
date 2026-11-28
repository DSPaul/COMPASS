using Autofac;
using COMPASS.Infra.IO;
using COMPASS.Infra.Updates;
using COMPASS.macOS.Services;

namespace COMPASS.macOS.DependencyInjection
{
    public class MacModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<IOService>().As<IIOService>();
            builder.RegisterType<UpdateService>().As<IUpdateService>();
        }
    }
}
