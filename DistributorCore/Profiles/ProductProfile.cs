using AutoMapper;
using DistributorCore.Model;
using DistributorCore.DTO;

namespace DistributorCore.Profiles
{
    public class ProductProfile : Profile
    {
        public ProductProfile()
        {
            CreateMap<Product, ProductReadDTO>();
            CreateMap<ProductWriteDTO, Product>();
        }
    }
}
