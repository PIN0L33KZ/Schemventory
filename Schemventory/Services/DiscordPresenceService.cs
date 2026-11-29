using DiscordRPC;
using DiscordRPC.Message;
using Schemventory.App;
using Serilog;

namespace Schemventory.Services;

public sealed class DiscordPresenceService
{
    private const string LogContext = "(DiscordPresenceService)";

    private DiscordRpcClient? _rpcClient;
    private string _requestedDetails = Constants.DiscordRecentProjectsDetails;

    public void Initialise()
    {
        if(!IsEnabled() || IsClientReady())
            return;

        try
        {
            Shutdown();

            _rpcClient = new DiscordRpcClient(Constants.DiscordApplicationId);
            _rpcClient.OnPresenceUpdate += DiscordClient_OnPresenceUpdate;
            _rpcClient.OnError += DiscordClient_OnError;

            if(!_rpcClient.Initialize() || !_rpcClient.IsInitialized)
            {
                Log.Warning("{LogContext} Discord Rich Presence initialisation failed. ApplicationId={ApplicationId}", LogContext, Constants.DiscordApplicationId);
                Shutdown();
                return;
            }

            _rpcClient.SetPresence(CreateDefaultPresence(_requestedDetails));

            Log.Information("{LogContext} Discord Rich Presence initialised. Details={Details}", LogContext, _requestedDetails);
        }
        catch(Exception exception)
        {
            Shutdown();

            Log.Warning(exception, "{LogContext} Failed to initialise Discord Rich Presence.", LogContext);
        }
    }

    public void UpdatePresence(string text)
    {
        if(!IsEnabled() || string.IsNullOrWhiteSpace(text))
            return;

        _requestedDetails = text.Trim();

        if(!IsClientReady())
        {
            Initialise();
            return;
        }

        try
        {
            _ = _rpcClient!.UpdateDetails(_requestedDetails);

            Log.Debug("{LogContext} Discord Rich Presence update submitted. Details={Details}", LogContext, _requestedDetails);
        }
        catch(Exception exception)
        {
            Log.Warning(exception, "{LogContext} Failed to update Discord Rich Presence. Details={Details}", LogContext, _requestedDetails);
        }
    }

    public void UpdatePresenceForProject(string projectName)
    {
        if(string.IsNullOrWhiteSpace(projectName))
            return;

        UpdatePresence(Constants.DiscordProjectDetailsPrefix + projectName.Trim());
    }

    public void Shutdown()
    {
        var hadClient = _rpcClient is not null;

        try
        {
            if(_rpcClient is not null)
            {
                _rpcClient.OnPresenceUpdate -= DiscordClient_OnPresenceUpdate;
                _rpcClient.OnError -= DiscordClient_OnError;
                _rpcClient.Dispose();
            }

            if(hadClient)
                Log.Debug("{LogContext} Discord RPC client shut down.", LogContext);
        }
        catch(Exception exception)
        {
            Log.Warning(exception, "{LogContext} Failed to dispose Discord RPC client.", LogContext);
        }
        finally
        {
            _rpcClient = null;
        }
    }

    public bool IsEnabled()
    {
        return Constants.DiscordEnabled;
    }

    private bool IsClientReady()
    {
        return _rpcClient is { IsInitialized: true };
    }

    private void DiscordClient_OnPresenceUpdate(object? sender, PresenceMessage message)
    {
        Log.Debug("{LogContext} Discord Rich Presence update confirmed. Details={Details}, RequestedDetails={RequestedDetails}", LogContext, message.Presence?.Details, _requestedDetails);
    }

    private void DiscordClient_OnError(object? sender, ErrorMessage message)
    {
        Log.Warning("{LogContext} Discord RPC returned an error. Code={Code}, Message={Message}, RequestedDetails={RequestedDetails}", LogContext, message.Code, message.Message, _requestedDetails);
    }

    private static RichPresence CreateDefaultPresence(string details)
    {
        return new RichPresence
        {
            Details = details,
            State = Constants.DiscordDefaultState,
            Timestamps = new Timestamps
            {
                Start = Program.ApplicationStartTime
            },
            Assets = new Assets
            {
                LargeImageKey = Constants.DiscordLargeImageKey,
                LargeImageText = Constants.AppName
            },
            Buttons =
            [
                new DiscordRPC.Button
                {
                    Label = Constants.DiscordWebsiteButtonLabel,
                    Url = Constants.AppUrl
                },
                new DiscordRPC.Button
                {
                    Label = Constants.DiscordStoreButtonLabel,
                    Url = Constants.AppStoreUrl
                }
            ]
        };
    }
}