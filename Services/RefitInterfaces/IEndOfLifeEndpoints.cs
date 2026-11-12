using Refit;
using System.Threading.Tasks;

namespace Services.RefitInterfaces
{
    public interface IEndOfLifeEndpoints
    {
        [Get("/products/{product}/releases/latest")]
        Task<ApiResponse<string>> GetProductData(string product);
    }
}
