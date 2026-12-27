using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.WORKORDER.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Linq;

namespace FarosAPI.WebApi.Modules.WORKORDER.Controllers
{
    [ApiController]
    [Route("api/workorder/matrix")]
    [Authorize]
    public class RuleMatrixController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public RuleMatrixController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // İş kodu ve gemi bayrağına göre (özel bayrak + "GEN" ortak kurallar) matrisi döner
        [HttpGet("{operationCode}")]
        public IActionResult GetByOperation(string operationCode, [FromQuery] string flagCode = "GEN")
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<RuleEffectMatrix>();
            var normalizedOp = operationCode.Trim().ToUpperInvariant();
            var normalizedFlag = string.IsNullOrWhiteSpace(flagCode) ? "GEN" : flagCode.Trim().ToUpperInvariant();

            var rows = os.GetObjectsQuery<RuleEffectMatrix>()
                .Where(r => r.SourceOperationCode == normalizedOp &&
                            (r.FlagCode == normalizedFlag || r.FlagCode == "GEN"))
                .OrderBy(r => r.SortOrder)
                .ToList();

            return Ok(new
            {
                operationCode = normalizedOp,
                flagCode = normalizedFlag,
                requirements = rows.Where(r => r.RuleType == MatrixRuleType.Requirement),
                applications = rows.Where(r => r.RuleType == MatrixRuleType.Application),
                affectedJobs = rows.Where(r => r.RuleType == MatrixRuleType.AffectedJob),
                recurrence = rows.FirstOrDefault(r => r.RecurrenceType != MatrixRecurrenceType.None)
            });
        }
    }
}