using System.Text.Json;

namespace HoneyBack.Servicios
{
    public interface IRecaptchaService
    {
        Task<bool> ValidarTokenAsync(string token);
    }

    public class RecaptchaService : IRecaptchaService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<RecaptchaService> _logger;
        private readonly IHostEnvironment _environment;

        private const string VerifyUrl = "https://www.google.com/recaptcha/api/siteverify";

        public RecaptchaService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<RecaptchaService> logger,
            IHostEnvironment environment)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
            _environment = environment;
        }

        public async Task<bool> ValidarTokenAsync(string token)
        {
            var secretKey = _configuration["Recaptcha:SecretKey"];
            if (string.IsNullOrWhiteSpace(secretKey))
            {
                var requerido = _configuration.GetValue("Recaptcha:Required", !_environment.IsDevelopment());
                if (requerido)
                {
                    _logger.LogError("Recaptcha:SecretKey no configurado y Recaptcha:Required activo: se rechaza la solicitud");
                    return false;
                }

                _logger.LogWarning("Recaptcha:SecretKey no configurado: validación omitida porque Recaptcha:Required está desactivado");
                return true;
            }

            if (string.IsNullOrWhiteSpace(token))
                return false;

            try
            {
                var client = _httpClientFactory.CreateClient();
                var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["secret"] = secretKey,
                    ["response"] = token
                });

                var response = await client.PostAsync(VerifyUrl, content);
                if (!response.IsSuccessStatusCode) return false;

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.GetProperty("success").GetBoolean();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al validar token reCAPTCHA");
                return false;
            }
        }
    }
}
