namespace GadgetHubAPI.Configuration
{
    public class ServiceUrlResolver
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ServiceUrlResolver(IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
        }

        public bool IsProductionHost =>
            (_httpContextAccessor.HttpContext?.Request.Host.Host ?? "")
            .Contains("runasp.net", StringComparison.OrdinalIgnoreCase);

        public ServiceUrlsOptions GetUrls()
        {
            if (IsProductionHost)
            {
                return new ServiceUrlsOptions
                {
                    ElectroCom = "https://gadgethub-electrocom.runasp.net",
                    TechWorld = "https://gadgethub-techworld.runasp.net",
                    GadgetCentral = "https://gadgethub-gadgetcentral.runasp.net",
                    GadgetHubWeb = "https://gadgethub.runasp.net"
                };
            }

            return new ServiceUrlsOptions
            {
                ElectroCom = _configuration["ServiceUrls:ElectroCom"] ?? "http://localhost:7077",
                TechWorld = _configuration["ServiceUrls:TechWorld"] ?? "http://localhost:7102",
                GadgetCentral = _configuration["ServiceUrls:GadgetCentral"] ?? "http://localhost:7007",
                GadgetHubWeb = _configuration["ServiceUrls:GadgetHubWeb"] ?? "http://localhost:7234"
            };
        }
    }
}
