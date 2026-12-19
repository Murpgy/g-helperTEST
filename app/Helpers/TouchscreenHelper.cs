using GHelper.Helpers;

public static class TouchscreenHelper
{

    public static async Task<bool?> GetStatusAsync()
    {
        try
        {
            ProcessHelper.RunAsAdmin();
            string result = await ProcessHelper.RunCMDasync("powershell",
                "(Get-PnpDevice -FriendlyName '*touch*screen*').Status");
            return result.Contains("OK");
        }
        catch (Exception ex)
        {
            Logger.WriteLine($"Can't get touchscreen status: {ex.Message}");
            return null;
        }
    }

    public static async Task ToggleTouchscreenAsync(bool status)
    {
        try
        {
            ProcessHelper.RunAsAdmin();
            await ProcessHelper.RunCMDasync("powershell",
                (status ? "Enable-PnpDevice" : "Disable-PnpDevice") +
                " -InstanceId (Get-PnpDevice -FriendlyName '*touch*screen*').InstanceId -Confirm:$false");
        }
        catch (Exception ex)
        {
            Logger.WriteLine($"Can't toggle touchscreen: {ex.Message}");
        }

    }
}
