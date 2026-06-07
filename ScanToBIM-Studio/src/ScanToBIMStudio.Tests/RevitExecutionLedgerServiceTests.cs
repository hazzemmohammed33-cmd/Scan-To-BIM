using ScanToBIMStudio.ScanToBim;
using System;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitExecutionLedgerServiceTests
    {
        [Fact]
        public void CreateRecordAndContainsIdentity_PreserveSuccessfulRunIdentity()
        {
            RevitExecutionLedgerRecord record =
                RevitExecutionLedgerService.CreateRecord(
                    "identity-1",
                    "D:/plans/office_1_ai_revit_action_plan.json",
                    new[]
                    {
                        new CreatedRevitElement
                        {
                            ActionId = "action_1",
                            ElementId = 42
                        }
                    },
                    new DateTime(2026, 6, 7, 12, 0, 0, DateTimeKind.Utc));

            Assert.Equal("identity-1", record.ExecutionIdentity);
            Assert.Equal(new[] { "42" }, record.CreatedElementIds);
            Assert.Equal(new[] { "action_1" }, record.ActionIds);
            Assert.True(
                RevitExecutionLedgerService.ContainsIdentity(
                    new List<RevitExecutionLedgerRecord> { record },
                    "identity-1"));
            Assert.False(
                RevitExecutionLedgerService.ContainsIdentity(
                    new List<RevitExecutionLedgerRecord> { record },
                    "identity-2"));
        }
    }
}

