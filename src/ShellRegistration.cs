using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using Microsoft.Win32;

namespace hpiconex;

static class ShellRegistration
{
    private static readonly string[] Extensions = [".hpi", ".gp3", ".ufo", ".ccx"];
    private const string MenuName = "Extract";
    private const string MenuIcon = "shell32.dll,45";

    public static void Register()
    {
        if (!IsAdministrator())
        {
            RestartAsAdmin("--register");
            return;
        }

        try
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName 
                ?? throw new InvalidOperationException("Could not determine executable path.");

            var command = $"\"{exePath}\" \"%1\"";

            foreach (var extension in Extensions)
            {
                // Create registry keys under SystemFileAssociations
                var sysAssocPath = $@"SystemFileAssociations\{extension}\shell\{MenuName}";
                
                using var extractKey = Registry.ClassesRoot.CreateSubKey(sysAssocPath);
                if (extractKey == null)
                    throw new InvalidOperationException($"Failed to create registry key for {extension}.");

                extractKey.SetValue("", MenuName);
                extractKey.SetValue("Icon", MenuIcon);

                using var commandKey = extractKey.CreateSubKey("command");
                if (commandKey == null)
                    throw new InvalidOperationException($"Failed to create command registry key for {extension}.");

                commandKey.SetValue("", command);
            }

            MessageBox.Show(
                $"Successfully registered '{MenuName}' context menu for {string.Join(", ", Extensions)} files.",
                "hpiconex - Registration Complete",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to register shell extension:\n\n{ex.Message}",
                "hpiconex - Registration Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    public static void Unregister()
    {
        if (!IsAdministrator())
        {
            RestartAsAdmin("--unregister");
            return;
        }

        try
        {
            foreach (var extension in Extensions)
            {
                var extractKeyPath = $@"SystemFileAssociations\{extension}\shell\{MenuName}";
                
                // Try to delete the Extract key
                Registry.ClassesRoot.DeleteSubKeyTree(extractKeyPath, throwOnMissingSubKey: false);

                // Clean up empty parent keys
                CleanupEmptyKeys($@"SystemFileAssociations\{extension}\shell");
                CleanupEmptyKeys($@"SystemFileAssociations\{extension}");
            }

            MessageBox.Show(
                $"Successfully unregistered '{MenuName}' context menu for {string.Join(", ", Extensions)} files.",
                "hpiconex - Unregistration Complete",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to unregister shell extension:\n\n{ex.Message}",
                "hpiconex - Unregistration Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static void CleanupEmptyKeys(string keyPath)
    {
        try
        {
            using var key = Registry.ClassesRoot.OpenSubKey(keyPath);
            if (key != null && key.SubKeyCount == 0 && key.ValueCount == 0)
            {
                Registry.ClassesRoot.DeleteSubKey(keyPath, throwOnMissingSubKey: false);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static void RestartAsAdmin(string argument)
    {
        var exePath = Process.GetCurrentProcess().MainModule?.FileName;
        if (exePath == null)
        {
            MessageBox.Show(
                "Could not determine executable path for elevation.",
                "hpiconex - Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = argument,
            UseShellExecute = true,
            Verb = "runas"
        };

        try
        {
            Process.Start(startInfo);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // User cancelled UAC prompt
            MessageBox.Show(
                "Administrator privileges are required to modify shell extensions.",
                "hpiconex - Elevation Required",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}

