#nullable enable
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Controllers
{
    [ApiController]
    [Route("api/endorsements/applications")]
    [Authorize]
    public class EndorsementApplicationsController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public EndorsementApplicationsController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        [HttpGet("{id:guid}")]
        public IActionResult GetById(Guid id)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<EndorsementApplication>();
            var app = os.GetObjectByKey<EndorsementApplication>(id);
            if (app == null)
                return NotFound(new { message = "EndorsementApplication bulunamadı." });

            return Ok(MapApplication(app));
        }

        [HttpPost]
        public IActionResult Create([FromBody] CreateEndorsementApplicationRequest req)
        {
            if (req.CrewOid == Guid.Empty)
                return BadRequest(new { message = "CrewOid zorunludur." });
            if (string.IsNullOrWhiteSpace(req.FlagCode))
                return BadRequest(new { message = "FlagCode zorunludur." });

            using var os = _objectSpaceFactory.CreateObjectSpace<EndorsementApplication>();
            var app = os.CreateObject<EndorsementApplication>();
            app.CrewOid = req.CrewOid;
            app.CompanyOid = req.CompanyOid;
            app.ShipOid = req.ShipOid;
            app.FlagCode = req.FlagCode.Trim().ToUpperInvariant();
            app.FormCode = req.FormCode;
            app.ApplicationNo = req.ApplicationNo;
            app.AppliedDate = req.AppliedDate;
            app.Notes = req.Notes;
            app.Status = EndorsementApplicationStatus.Draft;

            if (req.Items != null)
            {
                foreach (var it in req.Items)
                {
                    var end = os.CreateObject<Endorsement>();
                    end.Application = app;
                    end.EndorsementTypeCode = it.EndorsementTypeCode?.Trim().ToUpperInvariant();
                    end.EndorsementTypeName = it.EndorsementTypeName;
                    end.ExtrasCsv = it.ExtrasCsv;
                    app.Endorsements.Add(end);
                }
            }

            os.CommitChanges();
            return Ok(MapApplication(app));
        }

        private static object MapApplication(EndorsementApplication app) => new
        {
            app.Oid,
            app.RefCode,
            app.CrewOid,
            app.CompanyOid,
            app.ShipOid,
            app.FlagCode,
            app.FormCode,
            app.ApplicationNo,
            app.AppliedDate,
            app.ApplicationDocumentOid,
            app.Status,
            app.Notes,
            endorsements = app.Endorsements.Select(e => new
            {
                e.Oid,
                e.RefCode,
                e.EndorsementTypeCode,
                e.EndorsementTypeName,
                e.ExtrasCsv,
                e.ShortCode,
                e.Status,
                e.CraIssuedDate,
                e.CraExpiryDate,
                e.FullTermIssuedDate,
                e.FullTermExpiryDate,
                e.CertificateNo
            }).ToList()
        };

        public record CreateEndorsementApplicationRequest(
            Guid CrewOid,
            Guid? CompanyOid,
            Guid? ShipOid,
            string FlagCode,
            string? FormCode,
            string? ApplicationNo,
            DateTime? AppliedDate,
            string? Notes,
            List<CreateEndorsementChildItem>? Items);

        public record CreateEndorsementChildItem(
            string EndorsementTypeCode,
            string? EndorsementTypeName,
            string? ExtrasCsv);
    }
}