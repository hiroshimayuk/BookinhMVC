using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookinhMVC.Models
{
    // Bảng Lịch sử Giao dịch
    [Table("GiaoDichThanhToan")]
    public class GiaoDichThanhToan
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int MaGiaoDich { get; set; }

        public int MaBenhNhan { get; set; }

        public int? MaLich { get; set; } // Mã lịch hẹn (NULL nếu là giao dịch nạp tiền)

        [Required]
        [StringLength(50)]
        public string LoaiGiaoDich { get; set; } // Nạp tiền, Thanh toán phí khám

        [Required]
        [Column(TypeName = "decimal(18, 2)")]
        public decimal SoTien { get; set; }

        public DateTime NgayGiaoDich { get; set; } = DateTime.Now;

        [Required]
        [StringLength(50)]
        public string TrangThai { get; set; } // Thành công, Thất bại, Đang xử lý

        [Required]
        [StringLength(100)]
        public string MaThamChieu { get; set; } // Mã VNPAY/Momo/Transaction ID

        // Khóa ngoại
        [ForeignKey("MaBenhNhan")]
        public BenhNhan BenhNhan { get; set; }

        [ForeignKey("MaLich")]
        public LichHen LichHen { get; set; }
    }
}