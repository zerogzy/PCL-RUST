using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Test.UI;

[TestClass]
public sealed class FeedbackListTest
{
    [TestMethod]
    public void IssuesWithoutStatusLabelsAreGroupedByState()
    {
        var page = new PageSetupFeedbackViewModel();

        page.SetItems([_Issue("1", false), _Issue("2", true, "123"), _Issue("3", false, "6820804544")]);

        Assert.AreEqual("1", page.WaitingProcessRows.Single().Feedback.Id);
        Assert.AreEqual("2", page.CompletedRows.Single().Feedback.Id);
        Assert.AreEqual("3", page.ProcessingRows.Single().Feedback.Id);
    }

    private static FeedbackItem _Issue(string id, bool closed, params string[] labels) => new()
    {
        Id = id,
        Title = "标题",
        User = "某人",
        Content = "",
        Url = "",
        LabelIds = [.. labels],
        IsClosed = closed,
        Type = ""
    };
}
