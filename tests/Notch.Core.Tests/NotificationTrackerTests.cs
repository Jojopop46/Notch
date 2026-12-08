using Notch.Core;

namespace Notch.Core.Tests;

public class NotificationTrackerTests
{
    [Fact]
    public void FirstPoll_IgnoresNotificationsAlreadyThere()
    {
        var t = new NotificationTracker();
        Assert.Empty(t.NewIds([1, 2, 3]));
    }

    [Fact]
    public void LaterPolls_ReturnOnlyUnseenIds()
    {
        var t = new NotificationTracker();
        t.NewIds([1, 2]);
        Assert.Equal([3u], t.NewIds([1, 2, 3]));
        Assert.Empty(t.NewIds([1, 2, 3]));
    }

    [Fact]
    public void DismissedThenSameIdAgain_CountsAsNew()
    {
        var t = new NotificationTracker();
        t.NewIds([1]);
        t.NewIds([]);
        Assert.Equal([1u], t.NewIds([1]));
    }
}
