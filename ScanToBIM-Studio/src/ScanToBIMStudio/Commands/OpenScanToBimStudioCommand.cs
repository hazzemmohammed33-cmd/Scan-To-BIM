using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace ScanToBIMStudio.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class OpenScanToBimStudioCommand : IExternalCommand
    {
        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            try
            {
                App.OpenStudioWindow(commandData.Application);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("Scan-To-BIM Studio", "Could not open Studio:\n" + ex.Message);
                return Result.Failed;
            }
        }
    }
}
