using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using COMPASS.Infra.Collections;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.Logging;
using FlashCap;
using SkiaSharp;
namespace COMPASS.Infra.Avalonia.Camera
{
    public class VideoCaptureViewModel : ObservableObject, IAsyncDisposable
    {
        private readonly ICameraService _cameraService;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _captureLock = new(1, 1);
        private CaptureDevice? _activeDevice;
        private int _captureRevision;
        private bool _suppressCharacteristicRestart;
        private bool _isDisposed;

        public VideoCaptureViewModel(ICameraService cameraService, ILogger logger)
        {
            _cameraService = cameraService;
            _logger = logger;
            DeviceDescriptors = [];
            Characteristics = [];
        }

        #region Properties

        public RangeObservableCollection<CaptureDeviceDescriptor> DeviceDescriptors { get; }
        public RangeObservableCollection<VideoCharacteristics> Characteristics { get; }

        public CaptureDeviceDescriptor? SelectedDescriptor
        {
            get;
            set
            {
                if (SetProperty(ref field, value))
                {
                    _suppressCharacteristicRestart = true;
                    try
                    {
                        Characteristics.Clear();
                        Characteristics.AddRange((value?.Characteristics ?? [])
                            .Where(c => c.PixelFormat != PixelFormats.Unknown));
                        SelectedCharacteristic = Characteristics.FirstOrDefault();
                    }
                    finally
                    {
                        _suppressCharacteristicRestart = false;
                    }

                    //Different backends can advertise the same format, but must open a new stream.
                    RestartCapture();
                }
            }
        }
        public VideoCharacteristics? SelectedCharacteristic 
        { 
            get;
            set
            {
                if (SetProperty(ref field, value, ReferenceEqualityComparer.Instance) && !_suppressCharacteristicRestart)
                {
                    RestartCapture();
                }
            }
        }

        public SKBitmap? CurrentFrame
        {
            get => field;
            set
            {
                SKBitmap? previous = field;
                if (SetProperty(ref field, value))
                    previous?.Dispose();
            }
        }

        public string? CaptureErrorMessage
        {
            get;
            private set => SetProperty(ref field, value);
        }

        #endregion

        public AsyncRelayCommand RefreshCamerasCommand => field ??= new(RefreshCamerasAsync);
        private async Task RefreshCamerasAsync(CancellationToken cancellationToken)
        {
            if (_isDisposed) return;

            CaptureDeviceDescriptor[] cameras;
            CaptureErrorMessage = null;
            try
            {
                cameras = await _cameraService.ListCamerasAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                CaptureErrorMessage = $"Could not list capture devices: {ex.Message}";
                return;
            }

            CaptureDeviceDescriptor? previous = SelectedDescriptor;
            DeviceDescriptors.Clear();
            DeviceDescriptors.AddRange(cameras);
            SelectedDescriptor = cameras.FirstOrDefault(camera => previous != null &&
                camera.DeviceType == previous.DeviceType && Equals(camera.Identity, previous.Identity)) ?? cameras.FirstOrDefault();
        }

        private void RestartCapture()
        {
            if (_isDisposed) return;

            int revision = ++_captureRevision;
            CurrentFrame = null;
            CaptureErrorMessage = null;
            _ = UpdateCaptureAsync(revision, SelectedDescriptor, SelectedCharacteristic);
        }

        private bool IsCurrentCapture(int revision) => !_isDisposed && revision == _captureRevision;

        private async Task UpdateCaptureAsync(int revision, CaptureDeviceDescriptor? descriptor, VideoCharacteristics? requestedCharacteristic)
        {
            await _captureLock.WaitAsync();
            try
            {
                if (!IsCurrentCapture(revision)) return;
                await StopCapture();
                if (!IsCurrentCapture(revision) || descriptor == null || requestedCharacteristic == null) return;

                await StartCaptureAsync(revision, descriptor, requestedCharacteristic);
            }
            catch (Exception ex)
            {
                if (IsCurrentCapture(revision))
                    CaptureErrorMessage = $"Could not switch capture device: {ex.Message}";
            }
            finally
            {
                _captureLock.Release();
            }
        }

        private async Task StartCaptureAsync(int revision, CaptureDeviceDescriptor descriptor, VideoCharacteristics requestedCharacteristic)
        {
            //Some devices/drivers refuse certain video formats, so fall back to the other formats before giving up
            IEnumerable<VideoCharacteristics> candidateCharacteristics = Characteristics
                .Where(characteristic => characteristic != requestedCharacteristic)
                .Prepend(requestedCharacteristic)
                .ToList();

            Exception? lastException = null;
            foreach (VideoCharacteristics candidateCharacteristic in candidateCharacteristics)
            {
                //Stop if the selection changed while we were trying, a newer attempt is in charge now
                if (!IsCurrentCapture(revision)) return;

                CaptureDevice device;
                try
                {
                    device = await _cameraService.StartCapture(descriptor, candidateCharacteristic,
                        buffer => OnFrameCaptured(buffer, revision));
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    continue;
                }

                if (!IsCurrentCapture(revision))
                {
                    await device.DisposeAsync();
                    return;
                }

                _activeDevice = device;
                if (candidateCharacteristic != requestedCharacteristic)
                {
                    _suppressCharacteristicRestart = true;
                    try
                    {
                        SelectedCharacteristic = candidateCharacteristic;
                    }
                    finally
                    {
                        _suppressCharacteristicRestart = false;
                    }
                }
                return;
            }

            if (IsCurrentCapture(revision))
                CaptureErrorMessage = $"Could not start capture device: {lastException?.Message}";
        }

        private async Task StopCapture()
        {
            if (_activeDevice is not { } device) return;
            _activeDevice = null;

            //A device that fails to stop (e.g. unplugged) should not prevent starting the next one
            try
            {
                await device.StopAsync();
            }
            catch (Exception ex)
            {
                _logger.Warn($"Failed to stop capture device {device.Name}", ex);
            }

            try
            {
                await device.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.Warn($"Failed to dispose capture device {device.Name}", ex);
            }
        }

        private void OnFrameCaptured(PixelBuffer buffer, int revision)
        {
            ArraySegment<byte> image = buffer.ReferImage();

            //Update frame on UI thread
            Dispatcher.UIThread.Invoke(() =>
            {
                if (IsCurrentCapture(revision))
                    CurrentFrame = SKBitmap.Decode(image);
            });
        }

        public async ValueTask DisposeAsync()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            //No need to await the refresh, a late result can no longer start a capture once disposed
            RefreshCamerasCommand.Cancel();

            await _captureLock.WaitAsync();
            try
            {
                await StopCapture();
            }
            finally
            {
                CurrentFrame = null;
                _captureLock.Release();
            }
        }
    }

    [Factory]
    public class VideoCaptureViewModelFactory(ICameraService cameraService, ILogger logger)
    {
        public VideoCaptureViewModel Create() => new VideoCaptureViewModel(cameraService, logger);
    }
}
