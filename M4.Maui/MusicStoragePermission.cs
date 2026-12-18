namespace M4Maui;

public static class MusicStoragePermission
{
    public static Task<PermissionStatus> CheckAsync()
    {
#if ANDROID
        return Permissions.CheckStatusAsync<AudioPermission>();
#else
        return Task.FromResult(PermissionStatus.Granted);
#endif
    }

    public static Task<PermissionStatus> RequestAsync()
    {
#if ANDROID
        return Permissions.RequestAsync<AudioPermission>();
#else
        return Task.FromResult(PermissionStatus.Granted);
#endif
    }

#if ANDROID
    public sealed class AudioPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(33)
                ? new[] { (Android.Manifest.Permission.ReadMediaAudio, true) }
                : new[] { (Android.Manifest.Permission.ReadExternalStorage, true) };
    }
#endif
}
