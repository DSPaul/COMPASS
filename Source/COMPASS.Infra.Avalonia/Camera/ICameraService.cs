using FlashCap;
namespace COMPASS.Infra.Avalonia.Camera
{
    public interface ICameraService
    {
        /// <summary>
        /// List available cameras, requesting portal access when needed.
        /// </summary>
        /// <returns></returns>
        Task<CaptureDeviceDescriptor[]> ListCamerasAsync(CancellationToken cancellationToken);

        Task<CaptureDevice> StartCapture(CaptureDeviceDescriptor deviceDescriptor, VideoCharacteristics characteristics, Action<PixelBuffer> onFrameCaptured);
    }
}
