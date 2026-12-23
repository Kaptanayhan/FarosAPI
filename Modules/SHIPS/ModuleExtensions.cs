using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.SHIPS.Entities;
// using FarosAPI.WebApi.Modules.SHIPS.Entities;

namespace FarosAPI.WebApi.Modules.SHIPS
{
    public static class ShipsModuleExtensions
    {
        public static WebApiOptions AddShipsModule(this WebApiOptions options)
        {
            // Ship.cs eklediysen üstteki using ile bu satırı aç:
            options.BusinessObject<Ship>();
            options.BusinessObject<ShipHistory>();
            return options;
        }
    }
}