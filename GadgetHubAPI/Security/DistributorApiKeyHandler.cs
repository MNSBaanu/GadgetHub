namespace GadgetHubAPI.Security
{
    public class DistributorApiKeyHandler : DelegatingHandler
    {
        private readonly string? _apiKey;

        public DistributorApiKeyHandler(IConfiguration configuration)
        {
            _apiKey = configuration["DistributorApiKey"];
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrEmpty(_apiKey))
                request.Headers.TryAddWithoutValidation("X-Api-Key", _apiKey);
            return base.SendAsync(request, cancellationToken);
        }
    }
}
