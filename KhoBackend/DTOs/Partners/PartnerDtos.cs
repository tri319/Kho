using System.ComponentModel.DataAnnotations;

namespace KhoBackend.DTOs.Partners
{
    public class CustomerDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
        public decimal TotalPurchased { get; set; }
    }

    public class CreateCustomerDto
    {
        [Required(ErrorMessage = "Tên khách hàng không được để trống.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Số điện thoại không được để trống.")]
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
        public decimal TotalPurchased { get; set; } = 0m;
    }

    public class UpdateCustomerDto
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Tên khách hàng không được để trống.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Số điện thoại không được để trống.")]
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
        public decimal TotalPurchased { get; set; }
    }

    public class SupplierDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
    }

    public class CreateSupplierDto
    {
        [Required(ErrorMessage = "Tên nhà cung cấp không được để trống.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Số điện thoại không được để trống.")]
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
    }

    public class UpdateSupplierDto
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Tên nhà cung cấp không được để trống.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Số điện thoại không được để trống.")]
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
    }

    public class CustomerPagedQueryDto : KhoBackend.DTOs.Common.PaginationQueryDto
    {
        public string? Segment { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class SupplierPagedQueryDto : KhoBackend.DTOs.Common.PaginationQueryDto
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }
}
