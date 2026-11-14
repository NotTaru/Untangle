using System.Collections.Generic;
using NUnit.Framework;
using Untangle.Meta.EditorTools;

namespace Untangle.Meta.Tests
{
    public class MetaImporterTests
    {
        [Test]
        public void Csv_QuotedCellsCommasAndBlankRows()
        {
            var t = MetaImporter.ParseCsv("\"id\",\"title\"\r\n\"a\",\"Shh, Mochi's \"\"asleep\"\"\"\n\n");
            Assert.AreEqual("Shh, Mochi's \"asleep\"", t[1][1]);
        }

        [Test]
        public void Rows_MapByHeaderName_EmptyKeepsDefault_ReportsBadNumbers()
        {
            var problems = new List<string>();
            var rows = MetaImporter.ParseRows<QuestRow>("Quests",
                "title,id,icon,stat,target,rewardType,rewardAmount,weight,minLevel,extra\n" +
                "Solve 3,solve_3,paw,levelsSolved,3,coins,60,,,ignored\n" +
                ",,,,,,,,,\n" +
                "X,x,paw,levelsSolved,three,coins,1,1,1,\n", problems);
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("solve_3", rows[0].id);
            Assert.AreEqual(1, rows[0].weight);
            Assert.AreEqual(1, rows[0].minLevel);
            Assert.That(problems, Has.Some.Contains("Quests row 4: target 'three' is not a number"));
        }

        [Test]
        public void Rows_MissingRequiredColumnIsReported()
        {
            var problems = new List<string>();
            MetaImporter.ParseRows<LoginRow>("Login", "day,rewardAmount\n1,50\n", problems);
            Assert.That(problems, Has.Some.Contains("column 'rewardType' is missing"));
        }

        [Test]
        public void ProjectData_PassesValidation() => Assert.IsTrue(MetaImporter.Validate());
    }
}
