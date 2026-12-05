using AutoMapper;
using DistributorCore.Model;
using DistributorCore.DTO;

namespace DistributorCore.Profiles
{
    public class QuotationProfile : Profile
    {
        public QuotationProfile()
        {
            CreateMap<Quotation, QuotationResponseDTO>()
                .ForMember(dest => dest.ProductName, opt => opt.MapFrom(src => src.Product != null ? src.Product.Name : ""));
        }
    }
}
