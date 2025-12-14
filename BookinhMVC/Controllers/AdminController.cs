using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using BookinhMVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using System.Threading.Tasks;
using System.Linq;
using System;
using Microsoft.AspNetCore.Http;
using System.IO;


namespace BookinhMVC.Controllers
{
    public class AdminController : Controller
    {
        private readonly BookingContext _context;

        public AdminController(BookingContext context) => _context = context;

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var actionName = context.ActionDescriptor.RouteValues["action"];
            if (actionName == "Login" || actionName == "Logout")
            {
                base.OnActionExecuting(context);
                return;
            }

            // 🛑 MIDDLEWARE KIỂM TRA ROLE CHUNG
            var role = HttpContext.Session.GetString("UserRole");
            var adminId = HttpContext.Session.GetInt32("AdminId");

            // Chỉ Admin mới được truy cập nếu role là Admin và AdminId tồn tại
            if (string.IsNullOrEmpty(role) || role != "Admin" || adminId == null)
            {
                context.Result = RedirectToAction("Login", "Admin");
                return;
            }
            base.OnActionExecuting(context);
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        public async Task<IActionResult> Login(string username, string password)
        {
            // Lưu ý: Tên cột TenDangNhap và MatKhau cần phải đúng trong model NguoiDung
            var admin = await _context.NguoiDungs
                .FirstOrDefaultAsync(u => u.TenDangNhap == username && u.VaiTro == "Admin");

            var hasher = new PasswordHasher<NguoiDung>();
            if (admin != null && hasher.VerifyHashedPassword(admin, admin.MatKhau, password) == PasswordVerificationResult.Success)
            {
                // 🛑 KHÔNG XÓA TOÀN BỘ SESSION ĐỂ GIỮ LẠI TRẠNG THÁI CỦA DOCTOR/USER

                HttpContext.Session.SetString("UserRole", "Admin"); // Dùng key chung
                HttpContext.Session.SetString("AdminName", admin.TenDangNhap);
                HttpContext.Session.SetInt32("AdminId", admin.MaNguoiDung);
                return RedirectToAction("Index");
            }

            ViewBag.Error = "Tên đăng nhập hoặc mật khẩu không đúng";
            return View();
        }

        [HttpPost]
        public IActionResult Logout()
        {
            // 🛑 CHỈ XÓA CÁC KEY CỦA ADMIN
            HttpContext.Session.Remove("UserRole"); // Xóa UserRole để buộc kiểm tra lại
            HttpContext.Session.Remove("AdminName");
            HttpContext.Session.Remove("AdminId");

            return RedirectToAction("Login", "Admin");
        }

        // Dashboard admin
        public IActionResult Index()
        {
            ViewBag.UserCount = _context.NguoiDungs.Count();
            ViewBag.DoctorCount = _context.BacSis.Count();
            ViewBag.PatientCount = _context.BenhNhans.Count();
            ViewBag.DepartmentCount = _context.Khoas.Count();
            ViewBag.AppointmentCount = _context.LichHens.Count();
            ViewBag.ReviewCount = _context.DanhGias.Count();
            ViewBag.ArticleCount = _context.Articles.Count(); // Thêm số lượng bài viết
            return View();
        }

        // --------- CRUD Khoa ---------
        public async Task<IActionResult> Departments()
        {
            var departments = await _context.Khoas.AsNoTracking().ToListAsync();
            return View(departments);
        }

        public IActionResult CreateDepartment() => View();

        [HttpPost]
        public async Task<IActionResult> CreateDepartment(string tenKhoa, string moTa)
        {
            var model = new Khoa
            {
                TenKhoa = tenKhoa,
                MoTa = moTa,
                NgayTao = DateTime.Now
            };
            _context.Khoas.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Departments");
        }

        public async Task<IActionResult> EditDepartment(int id)
        {
            var dep = await _context.Khoas.FindAsync(id);
            if (dep == null) return NotFound();
            return View(dep);
        }

        [HttpPost]
        public async Task<IActionResult> EditDepartment(int id, string tenKhoa, string moTa)
        {
            var existing = await _context.Khoas.AsNoTracking().FirstOrDefaultAsync(k => k.MaKhoa == id);
            if (existing == null) return NotFound();
            var model = new Khoa
            {
                MaKhoa = id,
                TenKhoa = tenKhoa,
                MoTa = moTa,
                NgayTao = existing.NgayTao
            };
            _context.Khoas.Update(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Departments");
        }

        public async Task<IActionResult> DeleteDepartment(int id)
        {
            var dep = await _context.Khoas.FindAsync(id);
            if (dep == null) return NotFound();
            return View(dep);
        }

        [HttpPost, ActionName("DeleteDepartment")]
        public async Task<IActionResult> DeleteDepartmentConfirmed(int id)
        {
            var dep = await _context.Khoas.FindAsync(id);
            if (dep != null)
            {
                _context.Khoas.Remove(dep);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Departments");
        }

        public async Task<IActionResult> DepartmentDetails(int id)
        {
            var dep = await _context.Khoas.FindAsync(id);
            if (dep == null) return NotFound();
            return View(dep);
        }

        // --------- CRUD NguoiDung ---------
        public async Task<IActionResult> Users()
        {
            var users = await _context.NguoiDungs.AsNoTracking().ToListAsync();
            return View(users);
        }

        public IActionResult CreateUser() => View();

        [HttpPost]
        public async Task<IActionResult> CreateUser(string tenDangNhap, string matKhau, string vaiTro)
        {
            var model = new NguoiDung
            {
                TenDangNhap = tenDangNhap,
                VaiTro = vaiTro,
                NgayTao = DateTime.Now
            };
            var hasher = new PasswordHasher<NguoiDung>();
            model.MatKhau = hasher.HashPassword(model, matKhau);
            _context.NguoiDungs.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Users");
        }

        public async Task<IActionResult> EditUser(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost]
        public async Task<IActionResult> EditUser(int id, string tenDangNhap, string vaiTro, string newPassword)
        {
            var existing = await _context.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == id);
            if (existing == null) return NotFound();
            var model = new NguoiDung
            {
                MaNguoiDung = id,
                TenDangNhap = tenDangNhap,
                VaiTro = vaiTro,
                NgayTao = existing.NgayTao,
                MatKhau = existing.MatKhau
            };
            if (!string.IsNullOrEmpty(newPassword))
            {
                var hasher = new PasswordHasher<NguoiDung>();
                model.MatKhau = hasher.HashPassword(model, newPassword);
            }
            _context.NguoiDungs.Update(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Users");
        }

        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost, ActionName("DeleteUser")]
        public async Task<IActionResult> DeleteUserConfirmed(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user != null)
            {
                _context.NguoiDungs.Remove(user);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Users");
        }

        public async Task<IActionResult> UserDetails(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        // --------- CRUD BacSi ---------
        public async Task<IActionResult> Doctors()
        {
            var doctors = await _context.BacSis.Include(b => b.Khoa).AsNoTracking().ToListAsync();
            return View(doctors);
        }

        public IActionResult CreateDoctor()
        {
            ViewBag.Khoas = _context.Khoas.ToList();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateDoctor(
            string tenDangNhap,
            string hoTen,
            int maKhoa,
            string soDienThoai,
            string email,
            string moTa,
            IFormFile file)
        {
            // Tạo tài khoản người dùng cho bác sĩ với mật khẩu mặc định
            var nguoiDung = new NguoiDung
            {
                TenDangNhap = tenDangNhap,
                VaiTro = "BacSi",
                NgayTao = DateTime.Now
            };
            var hasher = new PasswordHasher<NguoiDung>();
            nguoiDung.MatKhau = hasher.HashPassword(nguoiDung, "123456"); // Mật khẩu mặc định

            _context.NguoiDungs.Add(nguoiDung);
            await _context.SaveChangesAsync();

            // Lưu file ảnh như hiện tại...
            string fileName = null;
            if (file != null && file.Length > 0)
            {
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploads))
                    Directory.CreateDirectory(uploads);

                fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }
            }

            // Tạo bác sĩ
            var model = new BacSi
            {
                MaNguoiDung = nguoiDung.MaNguoiDung, // Tự động lấy MaNguoiDung vừa tạo
                HoTen = hoTen,
                MaKhoa = maKhoa,
                SoDienThoai = soDienThoai,
                Email = email,
                HinhAnhBacSi = fileName,
                MoTa = moTa,
                NgayTao = DateTime.Now
            };
            _context.BacSis.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Doctors");
        }

        public async Task<IActionResult> EditDoctor(int id)
        {
            var doctor = await _context.BacSis.Include(b => b.NguoiDung).FirstOrDefaultAsync(b => b.MaBacSi == id);
            if (doctor == null) return NotFound();
            ViewBag.Khoas = _context.Khoas.ToList();
            return View(doctor);
        }

        [HttpPost]
        public async Task<IActionResult> EditDoctor(int id, int maNguoiDung, string hoTen, int maKhoa, string soDienThoai, string email, string hinhAnhBacSi, string moTa, IFormFile file)
        {
            var existing = await _context.BacSis.AsNoTracking().FirstOrDefaultAsync(b => b.MaBacSi == id);
            if (existing == null) return NotFound();

            // Xử lý upload file nếu có
            string fileName = hinhAnhBacSi; // Giữ tên file cũ nếu không upload file mới
            if (file != null && file.Length > 0)
            {
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploads))
                    Directory.CreateDirectory(uploads);

                fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }
            }

            var model = new BacSi
            {
                MaBacSi = id,
                MaNguoiDung = maNguoiDung,
                HoTen = hoTen,
                MaKhoa = maKhoa,
                SoDienThoai = soDienThoai,
                Email = email,
                HinhAnhBacSi = fileName,
                MoTa = moTa,
                NgayTao = existing.NgayTao
            };
            _context.BacSis.Update(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Doctors");
        }

        // GET: Admin/DeleteDoctor/{id}
        public async Task<IActionResult> DeleteDoctor(int id)
        {
            // Cần Include(b => b.Khoa) để hiển thị tên khoa trong View xác nhận
            var doctor = await _context.BacSis
                .Include(b => b.Khoa)
                .FirstOrDefaultAsync(b => b.MaBacSi == id);

            if (doctor == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy Bác sĩ này.";
                return RedirectToAction("Doctors");
            }
            return View(doctor);
        }


        // ***************************************************************
        // ĐÃ CẬP NHẬT LOGIC XÓA BÁC SĨ ĐỂ XỬ LÝ LỖI KHÓA NGOẠI
        // ***************************************************************
        [HttpPost, ActionName("DeleteDoctor")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDoctorConfirmed(int id)
        {
            var doctor = await _context.BacSis.FindAsync(id);

            if (doctor == null)
            {
                TempData["ErrorMessage"] = "Bác sĩ này không còn tồn tại.";
                return RedirectToAction("Doctors");
            }

            try
            {
                var maNguoiDung = doctor.MaNguoiDung;
                var hoTen = doctor.HoTen;

                // 1. XÓA DỮ LIỆU LIÊN QUAN: Xóa tất cả Lịch hẹn và Đánh giá liên quan

                // Xóa Đánh giá (DanhGias)
                var reviews = _context.DanhGias.Where(r => r.MaBacSi == id);
                _context.DanhGias.RemoveRange(reviews);

                // Xóa Lịch hẹn (LichHens)
                var appointments = _context.LichHens.Where(l => l.MaBacSi == id);
                _context.LichHens.RemoveRange(appointments);

                // Xóa Lịch Làm Việc (LichLamViecs)
                var schedules = _context.LichLamViecs.Where(l => l.MaBacSi == id);
                _context.LichLamViecs.RemoveRange(schedules);

                await _context.SaveChangesAsync();

                // 2. XÓA BÁC SĨ (BacSi)
                _context.BacSis.Remove(doctor);
                await _context.SaveChangesAsync();

                // 3. XÓA TÀI KHOẢN NGƯỜI DÙNG (NguoiDung) liên quan
                var nguoiDung = await _context.NguoiDungs.FindAsync(maNguoiDung);
                if (nguoiDung != null)
                {
                    _context.NguoiDungs.Remove(nguoiDung);
                    await _context.SaveChangesAsync();
                }

                TempData["SuccessMessage"] = $"Bác sĩ **{hoTen}** và tất cả dữ liệu liên quan đã được xóa thành công.";
                return RedirectToAction("Doctors");
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Đã xảy ra lỗi khi xóa Bác sĩ **{doctor.HoTen}**. Vui lòng kiểm tra log hệ thống. Lỗi: {ex.Message}";
                return RedirectToAction("Doctors");
            }
        }


        public async Task<IActionResult> DoctorDetails(int id)
        {
            var doctor = await _context.BacSis.Include(b => b.Khoa).FirstOrDefaultAsync(b => b.MaBacSi == id);
            if (doctor == null) return NotFound();
            return View(doctor);
        }

        // --------- CRUD BenhNhan ---------
        public async Task<IActionResult> Patients()
        {
            var patients = await _context.BenhNhans.AsNoTracking().ToListAsync();
            return View(patients);
        }

        public IActionResult CreatePatient() => View();

        [HttpPost]
        public async Task<IActionResult> CreatePatient(int maNguoiDung, string hoTen, DateTime ngaySinh, string gioiTinh, string soDienThoai, string email, string diaChi, string soBaoHiem, string hinhAnhBenhNhan)
        {
            var model = new BenhNhan
            {
                MaBenhNhan = maNguoiDung,
                HoTen = hoTen,
                NgaySinh = ngaySinh,
                GioiTinh = gioiTinh,
                SoDienThoai = soDienThoai,
                Email = email,
                DiaChi = diaChi,
                SoBaoHiem = soBaoHiem,
                HinhAnhBenhNhan = hinhAnhBenhNhan,
                NgayTao = DateTime.Now
            };
            _context.BenhNhans.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Patients");
        }

        public async Task<IActionResult> EditPatient(int id)
        {
            var patient = await _context.BenhNhans.FindAsync(id);
            if (patient == null) return NotFound();
            return View(patient);
        }

        [HttpPost]
        public async Task<IActionResult> EditPatient(IFormCollection form, IFormFile file)
        {
            var id = int.Parse(form["id"]);
            var patient = await _context.BenhNhans.FindAsync(id);
            if (patient == null) return NotFound();

            string fileName = form["hinhAnhBenhNhan"];
            if (file != null && file.Length > 0)
            {
                fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploads))
                {
                    Directory.CreateDirectory(uploads);
                }
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }
            }

            patient.HinhAnhBenhNhan = fileName;
            patient.HoTen = form["hoTen"];
            patient.NgaySinh = DateTime.Parse(form["ngaySinh"]);
            patient.GioiTinh = form["gioiTinh"];
            patient.SoDienThoai = form["soDienThoai"];
            patient.Email = form["email"];
            patient.DiaChi = form["diaChi"];
            patient.SoBaoHiem = form["soBaoHiem"];

            _context.BenhNhans.Update(patient);
            await _context.SaveChangesAsync();

            return RedirectToAction("Patients");
        }

        public async Task<IActionResult> DeletePatient(int id)
        {
            var patient = await _context.BenhNhans.FindAsync(id);
            if (patient == null) return NotFound();
            return View(patient);
        }

        [HttpPost, ActionName("DeletePatient")]
        public async Task<IActionResult> DeletePatientConfirmed(int id)
        {
            var patient = await _context.BenhNhans.FindAsync(id);
            if (patient != null)
            {
                // TODO: Cần thêm logic xóa các dữ liệu liên quan (LichHen, HoSoBenhAn, DanhGia, GiaoDichThanhToan)
                _context.BenhNhans.Remove(patient);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Patients");
        }

        public async Task<IActionResult> PatientDetails(int id)
        {
            var patient = await _context.BenhNhans.FindAsync(id);
            if (patient == null) return NotFound();
            return View(patient);
        }

        // --------- CRUD LichHen ---------

        public async Task<IActionResult> Appointments()
        {
            var appts = await _context.LichHens
                .Include(l => l.BenhNhan)
                .Include(l => l.BacSi)
                .ThenInclude(bs => bs.Khoa) // Lấy thông tin Khoa của Bác sĩ
                .AsNoTracking()
                .ToListAsync();
            return View(appts);
        }

        /// <summary>
        /// GET: Hiển thị form tạo Lịch hẹn mới. Tải dữ liệu Bác sĩ và Bệnh nhân cho dropdown.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> CreateAppointment()
        {
            // TẢI DỮ LIỆU BẮT BUỘC CHO DROPDOWN
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();

            return View();
        }

        /// <summary>
        /// POST: Xử lý tạo Lịch hẹn mới và kiểm tra trùng lặp lịch.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAppointment(LichHen appointment)
        {
            // Kiểm tra tính hợp lệ cơ bản (nếu bạn có Data Annotations trong Model)
            if (ModelState.IsValid)
            {
                // 1. KIỂM TRA TRÙNG LỊCH: Kiểm tra xem Bác sĩ đã có lịch hẹn khác tại cùng thời điểm chưa (và lịch hẹn đó không bị hủy)
                var exists = await _context.LichHens.AnyAsync(l =>
                    l.MaBacSi == appointment.MaBacSi &&
                    l.NgayGio == appointment.NgayGio &&
                    l.TrangThai != "Đã hủy");

                if (exists)
                {
                    // Nếu trùng lịch, thêm lỗi vào ModelState
                    ModelState.AddModelError("", "Thời gian này đã có lịch hẹn. Vui lòng chọn thời gian khác.");
                }
                else
                {
                    // 2. THIẾT LẬP TRẠNG THÁI MẶC ĐỊNH
                    if (string.IsNullOrEmpty(appointment.TrangThai))
                    {
                        appointment.TrangThai = "Chờ xác nhận";
                    }

                    // 3. LƯU VÀ CHUYỂN HƯỚNG
                    _context.Add(appointment);
                    await _context.SaveChangesAsync();
                    return RedirectToAction("Appointments");
                }
            }

            // Tải lại ViewBag nếu ModelState không hợp lệ hoặc trùng lịch để tránh lỗi khi render View
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();

            return View(appointment);
        }

        /// <summary>
        /// GET: Hiển thị form chỉnh sửa Lịch hẹn.
        /// </summary>
        public async Task<IActionResult> EditAppointment(int id)
        {
            var appt = await _context.LichHens.FindAsync(id);
            if (appt == null) return NotFound();

            // Tải dữ liệu cho dropdown
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();

            return View(appt);
        }

        /// <summary>
        /// POST: Xử lý cập nhật thông tin Lịch hẹn.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> EditAppointment(int id, int maBenhNhan, int maBacSi, DateTime ngayGio, string trieuChung, string trangThai)
        {
            var existing = await _context.LichHens.FindAsync(id);
            if (existing == null) return NotFound();

            // Ánh xạ dữ liệu từ form vào đối tượng hiện có
            existing.MaBenhNhan = maBenhNhan;
            existing.MaBacSi = maBacSi;
            existing.NgayGio = ngayGio;
            existing.TrieuChung = trieuChung;
            existing.TrangThai = trangThai; // Cho phép Admin thay đổi trạng thái

            _context.LichHens.Update(existing);
            await _context.SaveChangesAsync();
            return RedirectToAction("Appointments");
        }

        /// <summary>
        /// GET: Hiển thị trang xác nhận xóa Lịch hẹn.
        /// </summary>
        public async Task<IActionResult> DeleteAppointment(int id)
        {
            var appt = await _context.LichHens
                .Include(l => l.BenhNhan)
                .Include(l => l.BacSi)
                .FirstOrDefaultAsync(l => l.MaLich == id);
            if (appt == null) return NotFound();
            return View(appt);
        }

        /// <summary>
        /// POST: Xử lý xóa Lịch hẹn sau khi xác nhận.
        /// </summary>
        [HttpPost, ActionName("DeleteAppointment")]
        public async Task<IActionResult> DeleteAppointmentConfirmed(int id)
        {
            var appt = await _context.LichHens.FindAsync(id);
            if (appt != null)
            {
                _context.LichHens.Remove(appt);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Appointments");
        }

        /// <summary>
        /// Hiển thị chi tiết của một Lịch hẹn.
        /// </summary>
        public async Task<IActionResult> AppointmentDetails(int id)
        {
            var appt = await _context.LichHens
                .Include(l => l.BenhNhan)
                .Include(l => l.BacSi)
                .ThenInclude(bs => bs.Khoa)
                .FirstOrDefaultAsync(l => l.MaLich == id);
            if (appt == null) return NotFound();
            return View(appt);
        }


        // =========================================================
        // CRUD ĐÁNH GIÁ (Reviews)
        // =========================================================

        /// <summary>
        /// Hiển thị danh sách tất cả đánh giá.
        /// </summary>
        public async Task<IActionResult> Reviews()
        {
            var reviews = await _context.DanhGias
                .Include(r => r.BacSi)
                .Include(r => r.BenhNhan)
                .AsNoTracking()
                .ToListAsync();
            return View(reviews);
        }

        [HttpGet]
        public async Task<IActionResult> CreateReview()
        {
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();
            return View(new DanhGia());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateReview(DanhGia model)
        {
            // Remove navigation properties from ModelState (they cause validation issues)
            ModelState.Remove("BacSi");
            ModelState.Remove("BenhNhan");

            // Manual validation for foreign keys
            if (model.MaBacSi == 0 || model.MaBacSi == null)
            {
                ModelState.AddModelError("MaBacSi", "Vui lòng chọn Bác sĩ.");
            }

            if (model.MaBenhNhan == 0 || model.MaBenhNhan == null)
            {
                ModelState.AddModelError("MaBenhNhan", "Vui lòng chọn Bệnh nhân.");
            }

            if (model.DiemDanhGia == 0)
            {
                ModelState.AddModelError("DiemDanhGia", "Vui lòng chọn điểm đánh giá.");
            }

            if (ModelState.IsValid)
            {
                // Set NgayDanhGia if not already set
                if (model.NgayDanhGia == default(DateTime))
                {
                    model.NgayDanhGia = DateTime.Now;
                }

                _context.DanhGias.Add(model);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Thêm đánh giá thành công!";
                return RedirectToAction("Reviews");
            }

            // Reload dropdowns if validation fails
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();

            return View(model);
        }
        /// <summary>
        /// GET: Hiển thị form chỉnh sửa Đánh giá.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> EditReview(int id)
        {
            var review = await _context.DanhGias.FindAsync(id);
            if (review == null) return NotFound();

            // TẢI DỮ LIỆU BẮT BUỘC CHO DROPDOWN
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.Patients = await _context.BenhNhans.ToListAsync();
            return View(review);
        }

        /// <summary>
        /// POST: Xử lý cập nhật Đánh giá.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> EditReview(int id, int maBacSi, int maBenhNhan, int diemDanhGia, string nhanXet, DateTime ngayDanhGia)
        {
            var model = new DanhGia
            {
                MaDanhGia = id,
                MaBacSi = maBacSi,
                MaBenhNhan = maBenhNhan,
                DiemDanhGia = diemDanhGia,
                NhanXet = nhanXet,
                NgayDanhGia = ngayDanhGia
            };
            _context.DanhGias.Update(model);
            await _context.SaveChangesAsync();
            return RedirectToAction("Reviews");
        }

        /// <summary>
        /// Hiển thị chi tiết của một Đánh giá.
        /// </summary>
        public async Task<IActionResult> ReviewDetails(int id)
        {
            var review = await _context.DanhGias
                .Include(r => r.BacSi)
                .Include(r => r.BenhNhan)
                .FirstOrDefaultAsync(r => r.MaDanhGia == id);
            if (review == null) return NotFound();
            return View(review);
        }

        /// <summary>
        /// POST: Xử lý xóa Đánh giá sau khi xác nhận.
        /// </summary>
        [HttpPost, ActionName("DeleteReview")]
        public async Task<IActionResult> DeleteReviewConfirmed(int id)
        {
            var review = await _context.DanhGias.FindAsync(id);
            if (review != null)
            {
                _context.DanhGias.Remove(review);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Reviews");
        }


        // --------- CRUD LichLamViec ---------

        public IActionResult WorkSchedules(int? doctorId, DateTime? weekStart)
        {
            var query = _context.LichLamViecs
                .Include(l => l.BacSi)
                .ThenInclude(bs => bs.NguoiDung)
                .AsQueryable();

            if (doctorId.HasValue)
                query = query.Where(l => l.MaBacSi == doctorId.Value);

            // Sửa: Tính lại tuần bắt đầu từ thứ 2 gần nhất của weekStart (hoặc hôm nay nếu null)
            DateTime start;
            if (weekStart.HasValue)
            {
                int daysFromMonday = ((int)weekStart.Value.DayOfWeek + 6) % 7;
                start = weekStart.Value.AddDays(-daysFromMonday);
            }
            else
            {
                var today = DateTime.Today;
                int daysFromMonday = ((int)today.DayOfWeek + 6) % 7;
                start = today.AddDays(-daysFromMonday);
            }

            var schedules = query
                .Where(l => l.NgayLamViec >= start && l.NgayLamViec <= start.AddDays(6))
                .OrderBy(l => l.MaBacSi)
                .ThenBy(l => l.NgayLamViec)
                .ToList();

            ViewBag.Doctors = _context.BacSis.Include(bs => bs.NguoiDung).ToList();
            ViewBag.SelectedDoctor = doctorId;
            ViewBag.WeekStart = start;
            return View("WorkSchedules", schedules);
        }

        [HttpPost]
        public IActionResult ConfirmWorkSchedule(int id)
        {
            var schedule = _context.LichLamViecs.FirstOrDefault(l => l.MaLich == id);
            if (schedule != null)
            {
                schedule.TrangThai = "Đã xác nhận";
                _context.SaveChanges();
            }
            return RedirectToAction("WorkSchedules");
        }

        // GET: Admin/CreateWorkSchedule
        public IActionResult CreateWorkSchedule(int? doctorId, string date)
        {
            ViewBag.Doctors = _context.BacSis.Include(b => b.Khoa).ToList();
            var model = new LichLamViec();
            if (doctorId.HasValue) model.MaBacSi = doctorId.Value;
            if (!string.IsNullOrEmpty(date) && DateTime.TryParse(date, out var d)) model.NgayLamViec = d;
            return View(model);
        }

        // POST: Admin/CreateWorkSchedule
        [HttpPost]
        public async Task<IActionResult> CreateWorkSchedule(int MaBacSi, DateTime NgayLamViec, string GioBatDau, string GioKetThuc, string TrangThai)
        {
            var lich = new LichLamViec
            {
                MaBacSi = MaBacSi,
                NgayLamViec = NgayLamViec,
                ThuTrongTuan = ((int)NgayLamViec.DayOfWeek == 0 ? "8" : ((int)NgayLamViec.DayOfWeek + 1).ToString()),
                GioBatDau = TimeSpan.Parse(GioBatDau),
                GioKetThuc = TimeSpan.Parse(GioKetThuc),
                TrangThai = TrangThai,
                NgayTao = DateTime.Now
            };
            _context.LichLamViecs.Add(lich);
            await _context.SaveChangesAsync();
            return RedirectToAction("WorkSchedules");
        }

        // GET: Admin/EditWorkSchedule/{id}
        [HttpGet]
        public IActionResult EditWorkSchedule(int id)
        {
            ViewBag.Doctors = _context.BacSis.Include(b => b.Khoa).ToList();
            var model = _context.LichLamViecs.Include(l => l.BacSi).FirstOrDefault(l => l.MaLich == id);
            if (model == null) return NotFound();
            return View(model);
        }

        // POST: Admin/EditWorkSchedule
        [HttpPost]
        public async Task<IActionResult> EditWorkSchedule(int MaLich, int MaBacSi, DateTime NgayLamViec, string GioBatDau, string GioKetThuc, string TrangThai)
        {
            var lich = await _context.LichLamViecs.FindAsync(MaLich);
            if (lich == null) return NotFound();
            lich.MaBacSi = MaBacSi;
            lich.NgayLamViec = NgayLamViec;
            lich.ThuTrongTuan = ((int)NgayLamViec.DayOfWeek == 0 ? "8" : ((int)NgayLamViec.DayOfWeek + 1).ToString());
            lich.GioBatDau = TimeSpan.Parse(GioBatDau);
            lich.GioKetThuc = TimeSpan.Parse(GioKetThuc);
            lich.TrangThai = TrangThai;
            await _context.SaveChangesAsync();
            return RedirectToAction("WorkSchedules");
        }

        // GET: Admin/DeleteWorkSchedule/{id}
        [HttpGet]
        public IActionResult DeleteWorkSchedule(int id)
        {
            var model = _context.LichLamViecs.Include(l => l.BacSi).ThenInclude(b => b.Khoa).FirstOrDefault(l => l.MaLich == id);
            if (model == null) return NotFound();
            return View(model);
        }

        // POST: Admin/DeleteWorkSchedule
        [HttpPost, ActionName("DeleteWorkSchedule")]
        public async Task<IActionResult> DeleteWorkScheduleConfirmed(int MaLich)
        {
            var lich = await _context.LichLamViecs.FindAsync(MaLich);
            if (lich != null)
            {
                _context.LichLamViecs.Remove(lich);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("WorkSchedules");
        }

        // [HttpPost]
        public async Task<IActionResult> EditWorkSchedule(int? id, int? doctorId, string Ngay, string GioBatDau, string GioKetThuc, string actionType)
        {
            // ...
            return View();
        }
        public async Task<IActionResult> Profile()
        {
            ViewBag.Title = "Thông tin cá nhân";
            var adminName = HttpContext.Session.GetString("AdminName");
            if (string.IsNullOrEmpty(adminName))
            {
                // Chuyển hướng về trang đăng nhập nếu session không hợp lệ
                return RedirectToAction("Login");
            }

            // Lấy thông tin chi tiết của Admin từ database
            var admin = await _context.NguoiDungs
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.TenDangNhap == adminName && u.VaiTro == "Admin");

            if (admin == null)
            {
                // Có thể xảy ra nếu người dùng bị xóa khỏi DB nhưng session vẫn còn
                HttpContext.Session.Clear();
                return RedirectToAction("Login");
            }

            return View(admin);
        }

        // GET: /Admin/UpdateProfile - Hiển thị form cập nhật hồ sơ
        [HttpGet]
        public async Task<IActionResult> UpdateProfile()
        {
            ViewBag.Title = "Cập nhật hồ sơ";
            var adminName = HttpContext.Session.GetString("AdminName");
            var admin = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.TenDangNhap == adminName && u.VaiTro == "Admin");

            if (admin == null) return NotFound();

            // Lấy thông tin người dùng hiện tại để hiển thị trên form
            return View(admin);
        }

        // POST: /Admin/UpdateProfile - Xử lý cập nhật hồ sơ
        [HttpPost]
        public async Task<IActionResult> UpdateProfile(int maNguoiDung, string tenDangNhap, string email)
        {
            ViewBag.Title = "Cập nhật hồ sơ";
            var existing = await _context.NguoiDungs.FindAsync(maNguoiDung);

            if (existing == null || existing.VaiTro != "Admin") return NotFound();

            // Giả sử chỉ cho phép cập nhật TenDangNhap và Email
            existing.TenDangNhap = tenDangNhap;
            //existing.Email = email; // Cần thêm trường Email vào model NguoiDung nếu chưa có

            try
            {
                _context.NguoiDungs.Update(existing);
                await _context.SaveChangesAsync();

                // Cập nhật lại session nếu TenDangNhap thay đổi
                HttpContext.Session.SetString("AdminName", existing.TenDangNhap);
                TempData["SuccessMessage"] = "Cập nhật hồ sơ thành công!";
                return RedirectToAction("Profile");
            }
            catch (DbUpdateConcurrencyException)
            {
                ViewBag.Error = "Lỗi đồng thời khi cập nhật dữ liệu.";
            }
            catch (Exception ex)
            {
                ViewBag.Error = $"Lỗi: {ex.Message}";
            }

            return View(existing);
        }

        // GET: /Admin/ChangePassword - Hiển thị form đổi mật khẩu
        [HttpGet]
        public IActionResult ChangePassword()
        {
            ViewBag.Title = "Đổi mật khẩu";
            // Không cần truyền model, chỉ cần hiển thị form
            return View();
        }

        // POST: /Admin/ChangePassword - Xử lý đổi mật khẩu
        [HttpPost]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmNewPassword)
        {
            ViewBag.Title = "Đổi mật khẩu";
            var adminName = HttpContext.Session.GetString("AdminName");
            var admin = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.TenDangNhap == adminName && u.VaiTro == "Admin");

            if (admin == null) return RedirectToAction("Login");

            if (newPassword != confirmNewPassword)
            {
                ViewBag.Error = "Mật khẩu mới và xác nhận mật khẩu không khớp.";
                return View();
            }

            var hasher = new PasswordHasher<NguoiDung>();

            // 1. Xác minh mật khẩu cũ
            if (hasher.VerifyHashedPassword(admin, admin.MatKhau, currentPassword) == PasswordVerificationResult.Failed)
            {
                ViewBag.Error = "Mật khẩu hiện tại không đúng.";
                return View();
            }

            // 2. Hash mật khẩu mới và cập nhật
            admin.MatKhau = hasher.HashPassword(admin, newPassword);
            _context.NguoiDungs.Update(admin);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
            return RedirectToAction("Profile");
        }

        // GET: /Admin/Settings - Trang cài đặt
        public IActionResult Settings()
        {
            ViewBag.Title = "Cài đặt hệ thống";
            // Ở đây bạn có thể tải các cài đặt chung của hệ thống (ví dụ: tên bệnh viện, số điện thoại, v.v.)
            // và truyền vào View bằng ViewBag hoặc Model nếu cần.
            ViewBag.Message = "Đây là nơi quản lý các thiết lập chung của hệ thống (ví dụ: thông tin liên hệ, cấu hình email, v.v.).";
            return View();
        }

        // =========================================================
        // CRUD DANH MỤC BLOG (Categories)
        // =========================================================

        public async Task<IActionResult> BlogCategories()
        {
            var categories = await _context.Categories.AsNoTracking().ToListAsync();
            return View(categories);
        }

        public IActionResult CreateBlogCategory() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBlogCategory(string categoryName, string slug)
        {
            var model = new Category
            {
                CategoryName = categoryName,
                Slug = string.IsNullOrEmpty(slug) ? categoryName.ToLower().Replace(" ", "-") : slug,
                NgayTao = DateTime.Now
            };
            _context.Categories.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Thêm danh mục blog thành công!";
            return RedirectToAction("BlogCategories");
        }

        // --- Thêm Edit/Delete Category tương tự Khoa ---
        public async Task<IActionResult> EditBlogCategory(int id)
        {
            var cat = await _context.Categories.FindAsync(id);
            if (cat == null) return NotFound();
            return View(cat);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditBlogCategory(int id, string categoryName, string slug)
        {
            var existing = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.CategoryId == id);
            if (existing == null) return NotFound();

            var model = new Category
            {
                CategoryId = id,
                CategoryName = categoryName,
                Slug = string.IsNullOrEmpty(slug) ? categoryName.ToLower().Replace(" ", "-") : slug,
                NgayTao = existing.NgayTao // Giữ nguyên ngày tạo
            };
            _context.Categories.Update(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Cập nhật danh mục thành công!";
            return RedirectToAction("BlogCategories");
        }

        [HttpPost, ActionName("DeleteBlogCategory")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBlogCategoryConfirmed(int id)
        {
            // Kiểm tra xem danh mục có bài viết nào không
            var hasArticles = await _context.Articles.AnyAsync(a => a.CategoryId == id);
            if (hasArticles)
            {
                TempData["ErrorMessage"] = "Không thể xóa danh mục này vì vẫn còn bài viết đang sử dụng.";
                return RedirectToAction("BlogCategories");
            }

            var cat = await _context.Categories.FindAsync(id);
            if (cat != null)
            {
                _context.Categories.Remove(cat);
                await _context.SaveChangesAsync();
            }
            TempData["SuccessMessage"] = "Xóa danh mục thành công!";
            return RedirectToAction("BlogCategories");
        }

        // =========================================================
        // CRUD BÀI VIẾT (Articles)
        // =========================================================

        public async Task<IActionResult> Articles()
        {
            var articles = await _context.Articles
                .Include(a => a.Category)
                .Include(a => a.Author)
                .AsNoTracking()
                .OrderByDescending(a => a.PublishDate)
                .ToListAsync();
            return View(articles);
        }

        [HttpGet]
        public async Task<IActionResult> CreateArticle()
        {
            ViewBag.Categories = await _context.Categories.ToListAsync();
            // Lấy danh sách Admin/Editor làm tác giả
            ViewBag.Authors = await _context.NguoiDungs.Where(u => u.VaiTro == "Admin" || u.VaiTro == "Editor").ToListAsync();
            // SỬA: KHÔNG SET MẶC ĐỊNH AuthorId nữa. View sẽ hiển thị giá trị 0 hoặc null, buộc người dùng phải chọn.
            return View(new Article());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateArticle(Article model, IFormFile featureImage)
        {
            // Loại bỏ Navigation Properties khỏi ModelState để tránh lỗi validation
            ModelState.Remove("Author");
            ModelState.Remove("Category");
            ModelState.Remove("FeatureImageUrl");

            // ĐÃ BỎ QUA: Bỏ qua việc gán mặc định AuthorId nếu không có giá trị (vì ta muốn người dùng chọn)
            // if (model.AuthorId == 0) model.AuthorId = HttpContext.Session.GetInt32("AdminId") ?? 0;

            if (ModelState.IsValid)
            {
                // Xử lý upload ảnh đại diện (giống logic CreateDoctor)
                if (featureImage != null && featureImage.Length > 0)
                {
                    var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads/blog");
                    if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);

                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(featureImage.FileName);
                    var filePath = Path.Combine(uploads, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await featureImage.CopyToAsync(stream);
                    }
                    model.FeatureImageUrl = "/uploads/blog/" + fileName;
                }

                model.PublishDate = DateTime.Now;
                _context.Articles.Add(model);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Thêm bài viết thành công!";
                return RedirectToAction("Articles");
            }

            // Tải lại ViewBag nếu validation thất bại
            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Authors = await _context.NguoiDungs.Where(u => u.VaiTro == "Admin" || u.VaiTro == "Editor").ToListAsync();
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditArticle(int id)
        {
            var article = await _context.Articles.FindAsync(id);
            if (article == null) return NotFound();

            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Authors = await _context.NguoiDungs.Where(u => u.VaiTro == "Admin" || u.VaiTro == "Editor").ToListAsync();
            return View(article);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditArticle(Article model, IFormFile featureImage)
        {
            // Loại bỏ Navigation Properties khỏi ModelState để tránh lỗi validation
            ModelState.Remove("Author");
            ModelState.Remove("Category");
            ModelState.Remove("FeatureImageUrl");

            // 1. Tải đối tượng đang được theo dõi (TRACKED ENTITY)
            var existingArticle = await _context.Articles.FindAsync(model.ArticleId);
            if (existingArticle == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy bài viết cần chỉnh sửa.";
                return RedirectToAction("Articles");
            }

            // 2. Xử lý logic upload ảnh và cập nhật tên file
            string fileName = existingArticle.FeatureImageUrl; // Giữ file cũ
            if (featureImage != null && featureImage.Length > 0)
            {
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads/blog");
                if (!Directory.Exists(uploads)) Directory.CreateDirectory(uploads);

                fileName = Guid.NewGuid().ToString() + Path.GetExtension(featureImage.FileName);
                var filePath = Path.Combine(uploads, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await featureImage.CopyToAsync(stream);
                }
                fileName = "/uploads/blog/" + fileName; // Thêm đường dẫn tương đối
            }

            // 3. Cập nhật các thuộc tính từ model gửi lên vào đối tượng đang được theo dõi
            existingArticle.Title = model.Title;
            existingArticle.Slug = model.Slug;
            existingArticle.Summary = model.Summary;
            existingArticle.Content = model.Content;
            existingArticle.CategoryId = model.CategoryId;
            existingArticle.AuthorId = model.AuthorId; // GIỮ NGUYÊN AuthorId TỪ FORM CHỌN
            existingArticle.IsPublished = model.IsPublished;
            existingArticle.FeatureImageUrl = fileName;

            try
            {
                // 4. Gọi SaveChanges. EF Core tự động tạo lệnh UPDATE.
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Cập nhật bài viết thành công!";
                return RedirectToAction("Articles");
            }
            catch (DbUpdateException ex)
            {
                // Xử lý lỗi CSDL (ví dụ: lỗi trùng Slug)
                ModelState.AddModelError("", "Lỗi CSDL khi cập nhật. Chi tiết: " + ex.Message);
            }


            // Tải lại ViewBag nếu validation/DB lỗi
            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Authors = await _context.NguoiDungs.Where(u => u.VaiTro == "Admin" || u.VaiTro == "Editor").ToListAsync();
            // Trả về view với đối tượng model đã gửi (để giữ lại nội dung form)
            return View(model);
        }

        public async Task<IActionResult> DeleteArticle(int id)
        {
            var article = await _context.Articles
                .Include(a => a.Category)
                .Include(a => a.Author)
                .FirstOrDefaultAsync(a => a.ArticleId == id);
            if (article == null) return NotFound();
            return View(article);
        }

        [HttpPost, ActionName("DeleteArticle")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteArticleConfirmed(int id)
        {
            var article = await _context.Articles.FindAsync(id);
            if (article != null)
            {
                _context.Articles.Remove(article);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Xóa bài viết thành công!";
            }
            return RedirectToAction("Articles");
        }

        public async Task<IActionResult> ArticleDetails(int id)
        {
            var article = await _context.Articles
                .Include(a => a.Category)
                .Include(a => a.Author)
                .FirstOrDefaultAsync(a => a.ArticleId == id);
            if (article == null) return NotFound();
            return View(article);
        }
    }
}