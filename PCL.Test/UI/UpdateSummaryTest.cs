using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Test.UI;

[TestClass]
public sealed class UpdateSummaryTest
{
    [TestMethod]
    [DataRow(null, "")]
    [DataRow("- 修了更新\n", "- 修了更新")]
    [DataRow("<summary> 修了更新 </summary>\n更多", "修了更新")]
    public void NotesWithoutSummaryTagAreShownWhole(string? notes, string expected)
    {
        Assert.AreEqual(expected, PageSetupUpdateViewModel.ExtractSummary(notes));
    }
}
