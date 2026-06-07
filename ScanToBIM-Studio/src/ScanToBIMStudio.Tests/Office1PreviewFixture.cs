using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;

namespace ScanToBIMStudio.Tests
{
    internal static class Office1PreviewFixture
    {
        public static AiRevitActionPlan CreatePlan()
        {
            return new AiRevitActionPlan
            {
                CoordinateStatus = new CoordinateStatus
                {
                    Source = "project_transform_pending",
                    AllowLocalPlacementForDemo = true
                },
                Actions = new List<AiRevitAction>
                {
                    Action("create_wall"),
                    Action("create_wall"),
                    Action("create_wall"),
                    Action("create_floor"),
                    Action("create_ceiling"),
                    Action("review"),
                    Action("merge_wall_fragments"),
                    Action("ignore")
                }
            };
        }

        private static AiRevitAction Action(string name)
        {
            return new AiRevitAction { Action = name };
        }
    }
}

