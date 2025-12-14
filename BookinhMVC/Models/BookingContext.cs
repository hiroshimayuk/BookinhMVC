using Microsoft.EntityFrameworkCore;
using BookinhMVC.Models;

namespace BookinhMVC.Models
{
    public class BookingContext : DbContext
    {
        public BookingContext(DbContextOptions<BookingContext> options) : base(options) { }

        public DbSet<NguoiDung> NguoiDungs { get; set; }
        public DbSet<Khoa> Khoas { get; set; }
        public DbSet<BacSi> BacSis { get; set; }
        public DbSet<BenhNhan> BenhNhans { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<CsKh> CsKhs { get; set; }
        public DbSet<DanhGia> DanhGias { get; set; }
        public DbSet<HoSoBenhAn> HoSoBenhAns { get; set; }
        public DbSet<LichHen> LichHens { get; set; }
        public DbSet<LichLamViec> LichLamViecs { get; set; }
        public DbSet<Question> Questions { get; set; }

        // ============== THÊM CÁC DBSET MỚI ==============
        public DbSet<TaiKhoanBenhNhan> TaiKhoanBenhNhan { get; set; }
        public DbSet<GiaoDichThanhToan> GiaoDichThanhToan { get; set; }
        // ==============================================
        public DbSet<Category> Categories { get; set; }
        public DbSet<Article> Articles { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Cấu hình quan hệ 1-1 giữa BacSi và NguoiDung
            modelBuilder.Entity<BacSi>()
                .HasOne(b => b.NguoiDung)
                .WithOne(n => n.BacSi)
                .HasForeignKey<BacSi>(b => b.MaNguoiDung)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình quan hệ 1-1 giữa BenhNhan và NguoiDung với shared primary key
            modelBuilder.Entity<BenhNhan>()
                .HasKey(b => b.MaBenhNhan);

            modelBuilder.Entity<BenhNhan>()
                .Property(b => b.MaBenhNhan)
                .ValueGeneratedNever();

            modelBuilder.Entity<BenhNhan>()
                .HasOne(b => b.NguoiDung)
                .WithOne(u => u.BenhNhan)
                .HasForeignKey<BenhNhan>(b => b.MaBenhNhan)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình DanhGia để tránh vấn đề multiple cascade paths
            modelBuilder.Entity<DanhGia>()
                .HasOne(d => d.BacSi)
                .WithMany(b => b.DanhGias)
                .HasForeignKey(d => d.MaBacSi)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DanhGia>()
                .HasOne(d => d.BenhNhan)
                .WithMany(b => b.DanhGias)
                .HasForeignKey(d => d.MaBenhNhan)
                .OnDelete(DeleteBehavior.Restrict);

            // Cấu hình HoSoBenhAn
            modelBuilder.Entity<HoSoBenhAn>()
                .HasOne(h => h.BacSi)
                .WithMany(b => b.HoSoBenhAns)
                .HasForeignKey(h => h.MaBacSi)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HoSoBenhAn>()
                .HasOne(h => h.BenhNhan)
                .WithMany(b => b.HoSoBenhAns)
                .HasForeignKey(h => h.MaBenhNhan)
                .OnDelete(DeleteBehavior.Restrict);

            // Cấu hình LichHen
            modelBuilder.Entity<LichHen>()
                .HasOne(l => l.BacSi)
                .WithMany(b => b.LichHens)
                .HasForeignKey(l => l.MaBacSi)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<LichHen>()
                .HasOne(l => l.BenhNhan)
                .WithMany(b => b.LichHens)
                .HasForeignKey(l => l.MaBenhNhan)
                .OnDelete(DeleteBehavior.Restrict);

            // ============== CẤU HÌNH CHO PAYMENT MỚI ==============

            // 1. Cấu hình TaiKhoanBenhNhan (1:1 với BenhNhan, MaBenhNhan là PK/FK)
            modelBuilder.Entity<TaiKhoanBenhNhan>()
                .HasKey(t => t.MaBenhNhan); // Khóa chính là MaBenhNhan

            modelBuilder.Entity<TaiKhoanBenhNhan>()
                .Property(t => t.MaBenhNhan)
                .ValueGeneratedNever(); // Không tự tăng

            modelBuilder.Entity<TaiKhoanBenhNhan>()
                .HasOne(t => t.BenhNhan)
                .WithOne() // Không cần navigation property ngược lại trong BenhNhan
                .HasForeignKey<TaiKhoanBenhNhan>(t => t.MaBenhNhan)
                .OnDelete(DeleteBehavior.Cascade); // Nếu bệnh nhân bị xóa, tài khoản cũng xóa

            // 2. Cấu hình GiaoDichThanhToan (1:N với BenhNhan và LichHen)
            // Khóa ngoại BenhNhan (Quan trọng: Đặt Restrict để tránh xung đột Cascade)

            // Cấu hình GiaoDichThanhToan (1:N với BenhNhan)
            modelBuilder.Entity<GiaoDichThanhToan>()
                .HasOne(g => g.BenhNhan)
                .WithMany(b => b.GiaoDichThanhToans)
                .HasForeignKey(g => g.MaBenhNhan)
                .OnDelete(DeleteBehavior.ClientSetNull); // THAY THẾ Restrict bằng ClientSetNull

            // Cấu hình GiaoDichThanhToan (1:N với LichHen)
            modelBuilder.Entity<GiaoDichThanhToan>()
                .HasOne(g => g.LichHen)
                .WithMany()
                .HasForeignKey(g => g.MaLich)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.ClientSetNull); // THAY THẾ Restrict bằng ClientSetNull

            modelBuilder.Entity<Article>()
                .HasOne(a => a.Category)
                .WithMany(c => c.Articles)
                .HasForeignKey(a => a.CategoryId)
                .OnDelete(DeleteBehavior.Restrict); // Nếu xóa Category, không xóa Article liên quan

            // 2. Article -> NguoiDung (Author) (Bắt buộc)
            modelBuilder.Entity<Article>()
                .HasOne(a => a.Author)
                .WithMany(u => u.Articles)
                .HasForeignKey(a => a.AuthorId)
                .OnDelete(DeleteBehavior.Restrict); // Nếu xóa NguoiDung (Admin/Editor), không xóa Article liên quan

            // Cấu hình NguoiDung (để tránh lỗi multiple cascade paths, giữ nguyên)
            modelBuilder.Entity<NguoiDung>()
                .HasOne(n => n.BacSi)
                .WithOne(b => b.NguoiDung)
                .HasForeignKey<BacSi>(b => b.MaNguoiDung)
                .OnDelete(DeleteBehavior.Cascade);
            base.OnModelCreating(modelBuilder);
        }
    }
}