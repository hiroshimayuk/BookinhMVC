using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookinhMVC.Models
{
    // Bảng Số dư Tài khoản Bệnh nhân (1:1 với BenhNhans)
    [Table("TaiKhoanBenhNhan")]
    public class TaiKhoanBenhNhan
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int MaBenhNhan { get; set; }

        [Required]
        [Column(TypeName = "decimal(18, 2)")]
        public decimal SoDuHienTai { get; set; } = 0;

        public DateTime NgayCapNhatCuoi { get; set; }

        // Khóa ngoại
        [ForeignKey("MaBenhNhan")]
        public BenhNhan BenhNhan { get; set; }
    }
}