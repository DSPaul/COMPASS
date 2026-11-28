using COMPASS.macOS.Services;

namespace COMPASS.IntegrationTests.macOS
{
    [TestFixture]
    public class UpdateServiceTests
    {
        [Test]
        public void SwapBundleScript_EmbeddedInAssembly_IsAShellScript()
        {
            var macAssembly = typeof(UpdateService).Assembly;

            using Stream? scriptStream = macAssembly.GetManifestResourceStream("COMPASS.macOS.swap_bundle.sh");

            Assert.That(scriptStream, Is.Not.Null, "UpdateService needs the embedded swap script to install updates");
            using StreamReader scriptReader = new(scriptStream!);
            Assert.That(scriptReader.ReadToEnd(), Does.StartWith("#!/bin/sh"));
        }
    }
}
