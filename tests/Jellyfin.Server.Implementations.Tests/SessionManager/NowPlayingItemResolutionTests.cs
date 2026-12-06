using System;
using System.Reflection;
using System.Threading.Tasks;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Devices;
using MediaBrowser.Controller.Drawing;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Jellyfin.Server.Implementations.Tests.SessionManager;

public class NowPlayingItemResolutionTests
{
    [Fact]
    public async Task GetNowPlayingItem_SessionHoldsStaleInstance_ReturnsInstanceFromLibraryManager()
    {
        // Audio is not cached by the library manager, so each lookup yields a new instance. The one held
        // since playback start has user data from that moment (e.g. not a favorite yet) and must not be
        // reused for progress/stop reports, which save every user data field back.
        var id = Guid.NewGuid();
        var staleTrack = new Audio { Id = id };
        var freshTrack = new Audio { Id = id };

        var libraryManager = new Mock<ILibraryManager>();
        libraryManager.Setup(m => m.GetItemById(id)).Returns(freshTrack);

        await using var sessionManager = CreateSessionManager(libraryManager.Object);
        await using var session = new SessionInfo(Mock.Of<ISessionManager>(), NullLogger.Instance)
        {
            FullNowPlayingItem = staleTrack
        };

        var result = GetNowPlayingItem(sessionManager, session, id);

        Assert.Same(freshTrack, result);
        Assert.Same(freshTrack, session.FullNowPlayingItem);
    }

    [Fact]
    public async Task GetNowPlayingItem_LibraryManagerReturnsNull_FallsBackToSessionInstanceWithSameId()
    {
        var id = Guid.NewGuid();
        var heldTrack = new Audio { Id = id };

        await using var sessionManager = CreateSessionManager(Mock.Of<ILibraryManager>());
        await using var session = new SessionInfo(Mock.Of<ISessionManager>(), NullLogger.Instance)
        {
            FullNowPlayingItem = heldTrack
        };

        Assert.Same(heldTrack, GetNowPlayingItem(sessionManager, session, id));
    }

    [Fact]
    public async Task GetNowPlayingItem_LibraryManagerReturnsNull_DoesNotReturnSessionInstanceWithOtherId()
    {
        await using var sessionManager = CreateSessionManager(Mock.Of<ILibraryManager>());
        await using var session = new SessionInfo(Mock.Of<ISessionManager>(), NullLogger.Instance)
        {
            FullNowPlayingItem = new Audio { Id = Guid.NewGuid() }
        };

        Assert.Null(GetNowPlayingItem(sessionManager, session, Guid.NewGuid()));
        Assert.Null(session.FullNowPlayingItem);
    }

    private static BaseItem? GetNowPlayingItem(Emby.Server.Implementations.Session.SessionManager sessionManager, SessionInfo session, Guid itemId)
    {
        return (BaseItem?)typeof(Emby.Server.Implementations.Session.SessionManager)
            .GetMethod("GetNowPlayingItem", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(sessionManager, [session, itemId]);
    }

    private static Emby.Server.Implementations.Session.SessionManager CreateSessionManager(ILibraryManager libraryManager)
    {
        return new Emby.Server.Implementations.Session.SessionManager(
            NullLogger<Emby.Server.Implementations.Session.SessionManager>.Instance,
            Mock.Of<IEventManager>(),
            Mock.Of<IUserDataManager>(),
            Mock.Of<IServerConfigurationManager>(),
            libraryManager,
            Mock.Of<IUserManager>(),
            Mock.Of<IMusicManager>(),
            Mock.Of<IDtoService>(),
            Mock.Of<IImageProcessor>(),
            Mock.Of<IServerApplicationHost>(),
            Mock.Of<IDeviceManager>(),
            Mock.Of<IMediaSourceManager>(),
            Mock.Of<IHostApplicationLifetime>());
    }
}
