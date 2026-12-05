using Autofac;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.CodexCollections;
using COMPASS.Common.Features.Codices;
using COMPASS.Common.Features.Metadata;
using COMPASS.Common.Features.Tabs;
using ImageMagick;

namespace COMPASS.IntegrationTests.Common.Views;

[TestFixture]
public class CoverLifetimeTests
{
    [AvaloniaTest]
    public void DisplayedCodex_ClearedInOneTab_LeavesCoverUsableInAnotherTab()
    {
        using IContainer container = Helpers.SetupContainer(_ => { });
        using CollectionHandle collectionHandle = container.Resolve<CollectionManager>().GetOrCreateInitialCollectionVM();
        CodexCollectionVM collectionVm = collectionHandle.CollectionVM;
        DirectoryInfo coverDirectory = Directory.CreateTempSubdirectory();
        try
        {
            string coverPath = Path.Combine(coverDirectory.FullName, "cover.png");
            using MagickImage coverFile = new(MagickColors.White, 20, 20);
            coverFile.Write(coverPath);
            Codex codex = new(collectionVm.Collection) { CoverArtPath = coverPath };
            collectionVm.Collection.AllCodices.Add(codex);
            CodexViewModel codexVm = collectionVm.AllCodexVms.Single(candidate => candidate.GetModel() == codex);
            TabsViewModel tabsVm = container.Resolve<TabsViewModel>();
            CodexInfoViewModel activeInfo = tabsVm.CreateTab(collectionVm).CurrentLayout.CodexInfoVM;
            CodexInfoViewModel otherInfo = tabsVm.CreateTab(collectionVm).CurrentLayout.CodexInfoVM;
            activeInfo.DisplayedCodex = codexVm;
            otherInfo.DisplayedCodex = codexVm;
            Image coverImage = new() { Source = otherInfo.DisplayedCodex.Cover };

            activeInfo.DisplayedCodex = null;
            Dispatcher.UIThread.RunJobs();

            Assert.That(coverImage.Source, Is.Not.Null);
            Assert.That(otherInfo.DisplayedCodex.Cover, Is.SameAs(coverImage.Source));
            Assert.DoesNotThrow(() => _ = coverImage.Source!.Size);
        }
        finally
        {
            coverDirectory.Delete(recursive: true);
        }
    }

    [AvaloniaTest]
    public void DeepDispose_WithPreviewStillOnAnImage_LeavesItsBitmapUsable()
    {
        SourceMetadata metadata = new() { Cover = new MagickImage(MagickColors.White, 20, 20) };
        SourceMetadataViewModel metadataVm = new(metadata);
        Image previewImage = new() { Source = metadataVm.Cover };

        metadataVm.DeepDispose();

        Assert.That(metadataVm.Cover, Is.Null);
        Assert.That(previewImage.Source, Is.Not.Null);
        Assert.DoesNotThrow(() => _ = previewImage.Source!.Size);
    }
}
