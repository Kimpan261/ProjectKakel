using AutoMapper;
using ProjectKakel.Models;
using ProjectKakel.DTOs;

namespace ProjectKakel.Mappings
{
    public class AutoMapperProfile : Profile
    {
        public AutoMapperProfile()
        {
            // Maps the complex Project Entity to a clean, flat ProjectDto
            CreateMap<Project, ProjectDto>()
                .ForMember(dest => dest.CompanyName, opt => opt.MapFrom(src => src.Company != null ? src.Company.Name : "Unknown"))
                .ForMember(dest => dest.CompanyDescription, opt => opt.MapFrom(src => src.Company != null && src.Company.Description != null ? src.Company.Description : ""))
                .ForMember(dest => dest.LoanAmount, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.LoanAmount : "—"))
                .ForMember(dest => dest.LoanOwner, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.LoanOwner : "—"))
                .ForMember(dest => dest.Risk, opt => opt.MapFrom(src => 
                    src.LoanInformation != null && !string.IsNullOrEmpty(src.LoanInformation.Risk) ? src.LoanInformation.Risk : 
                    (src.Risk != null ? src.Risk.Name : "—")))
                .ForMember(dest => dest.LTV, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.LTV : "—"))
                .ForMember(dest => dest.Securities, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.Securities : "—"))
                .ForMember(dest => dest.ExtensionPossibility, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.ExtensionPossibility : "—"))
                .ForMember(dest => dest.DateOfSign, opt => opt.MapFrom(src => src.LoanInformation != null ? src.LoanInformation.DateOfSign : "—"))
                .ForMember(dest => dest.InterestRate, opt => opt.MapFrom(src => src.Interest != null ? src.Interest.IntrestRate : 0m))
                .ForMember(dest => dest.InterestType, opt => opt.MapFrom(src => src.Interest != null ? src.Interest.InterestType : "—"))
                .ForMember(dest => dest.AreaName, opt => opt.MapFrom(src => src.Area != null ? src.Area.Name : "—"));
        }
    }
}
