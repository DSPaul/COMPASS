using FlashCap;

namespace COMPASS.Infra.Avalonia.Camera
{
    internal class CameraService : ICameraService
    {
        public async Task<CaptureDeviceDescriptor[]> ListCamerasAsync(CancellationToken cancellationToken)
        {
            var cameras = (await new CaptureDevices().GetDescriptorsAsync(cancellationToken))
                .Where(camera => camera.Characteristics.Any())
                .ToArray();

            //PipeWire exposes the same cameras as V4L2, so only fall back to V4L2 when PipeWire has none
            return cameras.Any(camera => camera.DeviceType == DeviceTypes.PipeWire)
                ? cameras.Where(camera => camera.DeviceType != DeviceTypes.V4L2).ToArray()
                : cameras;
        }

        public async Task<CaptureDevice> StartCapture(CaptureDeviceDescriptor deviceDescriptor, VideoCharacteristics characteristics, Action<PixelBuffer> onFrameCaptured)
        {
            var captureDevice = await deviceDescriptor.OpenAsync(characteristics, async bufferScope =>
            {
                onFrameCaptured?.Invoke(bufferScope.Buffer);
                bufferScope.ReleaseNow();
            });

            try
            {
                await captureDevice.StartAsync();
                return captureDevice;
            }
            catch
            {
                await captureDevice.DisposeAsync();
                throw;
            }
        }
    }
}
