using Microsoft.AspNetCore.Mvc;
using BookinhMVC.Models;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Net;
using QRCoder;
using System.Text;

namespace BookinhMVC.Controllers
{
    public class DoctorController : Controller
    {
        private readonly BookingContext _context;

        public DoctorController(BookingContext context)
        {
            _context = context;
        }

        // ===================================================================
        // MIDDLEWARE KIỂM TRA ĐĂNG NHẬP (Độc lập)
        // ===================================================================
        private bool IsDoctorLoggedIn()
        {
            var role = HttpContext.Session.GetString("UserRole");
            var id = HttpContext.Session.GetInt32("DoctorId");

            // Chỉ coi là Doctor nếu Role là BacSi VÀ DoctorId tồn tại
            if (role != "BacSi" || id == null) return false;

            // Xác minh lại trong DB
            var user = _context.Set<NguoiDung>().FirstOrDefault(u => u.MaNguoiDung == id && u.VaiTro == "BacSi");
            return user != null;
        }

        // ===================================================================
        // ĐĂNG NHẬP / ĐĂNG XUẤT (Độc lập)
        // ===================================================================
        [HttpGet]
        public IActionResult Login()
        {
            return View("Login");
        }

        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            var user = _context.NguoiDungs.FirstOrDefault(u => u.TenDangNhap == username && u.VaiTro == "BacSi");
            if (user != null)
            {
                var hasher = new PasswordHasher<NguoiDung>();
                var result = hasher.VerifyHashedPassword(user, user.MatKhau, password);
                if (result == PasswordVerificationResult.Success)
                {
                    // 🛑 KHÔNG XÓA TOÀN BỘ SESSION ĐỂ GIỮ LẠI TRẠNG THÁI CỦA ADMIN/USER

                    HttpContext.Session.SetInt32("DoctorId", user.MaNguoiDung);
                    HttpContext.Session.SetString("UserRole", "BacSi"); // Dùng key chung
                    HttpContext.Session.SetString("DoctorName", user.TenDangNhap);

                    var bacSi = _context.BacSis.FirstOrDefault(b => b.MaNguoiDung == user.MaNguoiDung);
                    if (bacSi != null)
                    {
                        HttpContext.Session.SetInt32("MaBacSi", bacSi.MaBacSi);
                        HttpContext.Session.SetString("DoctorImage", bacSi.HinhAnhBacSi ?? "default.jpg");
                    }
                    return RedirectToAction("Appointments");
                }
            }
            ViewBag.Error = "Sai tài khoản hoặc không phải bác sĩ.";
            return View("Login");
        }

        public IActionResult Logout()
        {
            // 🛑 CHỈ XÓA CÁC KEY LIÊN QUAN ĐẾN DOCTOR
            HttpContext.Session.Remove("DoctorId");
            HttpContext.Session.Remove("UserRole"); // Xóa UserRole để buộc kiểm tra lại
            HttpContext.Session.Remove("DoctorName");
            HttpContext.Session.Remove("MaBacSi");
            HttpContext.Session.Remove("DoctorImage");

            return RedirectToAction("Login", "Doctor");
        }

        // ===================================================================
        // THÔNG TIN CÁ NHÂN (PROFILE)
        // ===================================================================
        [HttpGet]
        public IActionResult Profile()
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");
            var maNguoiDung = HttpContext.Session.GetInt32("DoctorId");

            // Dùng Include() để tải thông tin Khoa
            var bacSi = _context.Set<BacSi>()
                .Include(b => b.Khoa)
                .FirstOrDefault(b => b.MaNguoiDung == maNguoiDung);

            if (bacSi == null)
            {
                return RedirectToAction("Login");
            }
            return View(bacSi);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProfile(int MaBacSi, string HoTen, string SoDienThoai, string Email, string MoTa, IFormFile profileImage)
        {
            var doctor = await _context.BacSis.FindAsync(MaBacSi);
            if (doctor == null) return RedirectToAction("Profile");

            doctor.HoTen = HoTen;
            doctor.SoDienThoai = SoDienThoai;
            doctor.Email = Email;
            doctor.MoTa = MoTa;

            if (profileImage != null && profileImage.Length > 0)
            {
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                var fileName = $"{Guid.NewGuid()}_{Path.GetFileName(profileImage.FileName)}";
                var filePath = Path.Combine(uploadPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await profileImage.CopyToAsync(stream);
                }

                if (!string.IsNullOrEmpty(doctor.HinhAnhBacSi) && doctor.HinhAnhBacSi != "default.jpg")
                {
                    var oldPath = Path.Combine(uploadPath, doctor.HinhAnhBacSi);
                    if (System.IO.File.Exists(oldPath))
                        System.IO.File.Delete(oldPath);
                }

                doctor.HinhAnhBacSi = fileName;
                HttpContext.Session.SetString("DoctorImage", fileName);
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Cập nhật thông tin thành công!";
            return RedirectToAction("Profile");
        }

        // ===================================================================
        // ĐỔI MẬT KHẨU (CHANGE PASSWORD)
        // ===================================================================
        [HttpGet]
        public IActionResult ChangePassword()
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> RequestChangePasswordOtp()
        {
            var doctorId = HttpContext.Session.GetInt32("DoctorId");
            if (!IsDoctorLoggedIn() || doctorId == null)
                return Json(new { success = false, message = "Chưa đăng nhập." });

            var doctor = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == doctorId);
            var bacSi = await _context.BacSis.FirstOrDefaultAsync(b => b.MaNguoiDung == doctorId);

            if (bacSi == null || string.IsNullOrEmpty(bacSi.Email))
                return Json(new { success = false, message = "Không tìm thấy email của bác sĩ." });

            string otp = new Random().Next(100000, 999999).ToString();
            HttpContext.Session.SetString("ChangePasswordOtp", otp);
            HttpContext.Session.SetString("ChangePasswordOtpTime", DateTime.Now.ToString());

            try
            {
                var mail = new MailMessage
                {
                    From = new MailAddress("hienquangtranht1@gmail.com", "BỆNH VIỆN FOUR_ROCK"),
                    Subject = "Mã OTP đổi mật khẩu",
                    Body = $"Xin chào {doctor.TenDangNhap},\nMã OTP của bạn là: {otp}\nMã này có hiệu lực trong 5 phút.",
                    IsBodyHtml = false
                };
                mail.To.Add(bacSi.Email);

                using var smtp = new SmtpClient("smtp.gmail.com", 587)
                {
                    Credentials = new NetworkCredential("hienquangtranht1@gmail.com", "aigh nsyp dgyu emhc"),
                    EnableSsl = true
                };

                await smtp.SendMailAsync(mail);
                return Json(new { success = true, message = "Mã OTP đã được gửi đến email của bạn." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Không thể gửi OTP: " + ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ChangePassword(string oldPassword, string newPassword, string confirmPassword, string verificationCode)
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");

            var doctorId = HttpContext.Session.GetInt32("DoctorId");
            var doctor = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == doctorId);

            if (doctor == null)
            {
                TempData["cp_message"] = "Không tìm thấy thông tin bác sĩ.";
                return RedirectToAction("ChangePassword");
            }

            var hasher = new PasswordHasher<NguoiDung>();
            if (hasher.VerifyHashedPassword(doctor, doctor.MatKhau, oldPassword) != PasswordVerificationResult.Success)
            {
                TempData["cp_message"] = "Mật khẩu cũ không đúng.";
                return RedirectToAction("ChangePassword");
            }

            if (newPassword != confirmPassword)
            {
                TempData["cp_message"] = "Mật khẩu mới và xác nhận không khớp.";
                return RedirectToAction("ChangePassword");
            }

            var sessionOtp = HttpContext.Session.GetString("ChangePasswordOtp");
            var sessionOtpTime = HttpContext.Session.GetString("ChangePasswordOtpTime");

            if (string.IsNullOrEmpty(sessionOtp) || string.IsNullOrEmpty(sessionOtpTime))
            {
                TempData["cp_message"] = "Mã OTP đã hết hạn hoặc chưa được gửi.";
                return RedirectToAction("ChangePassword");
            }

            if (verificationCode != sessionOtp)
            {
                TempData["cp_message"] = "Mã OTP không đúng.";
                return RedirectToAction("ChangePassword");
            }

            if (DateTime.TryParse(sessionOtpTime, out var otpTime) && (DateTime.Now - otpTime).TotalMinutes > 5)
            {
                TempData["cp_message"] = "Mã OTP đã hết hạn.";
                return RedirectToAction("ChangePassword");
            }

            doctor.MatKhau = hasher.HashPassword(doctor, newPassword);
            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("ChangePasswordOtp");
            HttpContext.Session.Remove("ChangePasswordOtpTime");

            TempData["cp_message"] = "Đổi mật khẩu thành công!";
            return RedirectToAction("ChangePassword");
        }


        // ===================================================================
        // QUẢN LÝ LỊCH HẸN (APPOINTMENTS)
        // ===================================================================
        public async Task<IActionResult> Appointments(DateTime? date)
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");
            var filterDate = date ?? DateTime.Today;

            ViewData["FilterDate"] = filterDate.ToString("yyyy-MM-dd");

            // 1. Lấy tất cả lịch làm việc ĐÃ XÁC NHẬN của bác sĩ trong ngày
            var workSchedules = await _context.Set<LichLamViec>()
                .Where(lv => lv.MaBacSi == maBacSi
                         && lv.NgayLamViec == filterDate.Date
                         && lv.TrangThai == "Đã xác nhận")
                .ToListAsync();

            // 2. TÍNH TOÁN KHUNG GIỜ LÀM VIỆC THỰC TẾ
            TimeSpan actualStartTime = new TimeSpan(23, 59, 59);
            TimeSpan actualEndTime = new TimeSpan(0, 0, 0);
            bool hasSchedule = false;

            if (workSchedules.Any())
            {
                hasSchedule = true;
                actualStartTime = workSchedules.Min(lv => lv.GioBatDau);
                actualEndTime = workSchedules.Max(lv => lv.GioKetThuc);
            }

            if (!hasSchedule)
            {
                actualStartTime = new TimeSpan(7, 0, 0);
                actualEndTime = new TimeSpan(7, 30, 0);
            }

            // LÀM TRÒN: Đảm bảo giờ bắt đầu tròn 30 phút, giờ kết thúc tròn 30 phút TIẾP THEO
            if (actualStartTime.Minutes > 0 && actualStartTime.Minutes <= 30)
                actualStartTime = actualStartTime.Subtract(TimeSpan.FromMinutes(actualStartTime.Minutes)).Add(TimeSpan.FromMinutes(30));
            else if (actualStartTime.Minutes > 30)
                actualStartTime = actualStartTime.Subtract(TimeSpan.FromMinutes(actualStartTime.Minutes)).Add(TimeSpan.FromHours(1));
            else if (actualStartTime.Minutes == 0)
                actualStartTime = actualStartTime;

            if (actualEndTime.Minutes > 0 && actualEndTime.Minutes <= 30)
                actualEndTime = actualEndTime.Subtract(TimeSpan.FromMinutes(actualEndTime.Minutes)).Add(TimeSpan.FromMinutes(30));
            else if (actualEndTime.Minutes > 30)
                actualEndTime = actualEndTime.Subtract(TimeSpan.FromMinutes(actualEndTime.Minutes)).Add(TimeSpan.FromHours(1));


            // Đặt khung giờ vào ViewData để View sử dụng
            ViewData["ActualStartTime"] = actualStartTime;
            ViewData["ActualEndTime"] = actualEndTime;
            ViewData["HasSchedule"] = hasSchedule;

            // 3. Lấy tất cả lịch hẹn trong ngày
            var appointments = await (from lh in _context.Set<LichHen>()
                                      join bn in _context.Set<BenhNhan>() on lh.MaBenhNhan equals bn.MaBenhNhan
                                      where lh.MaBacSi == maBacSi
                                      && lh.NgayGio.Date == filterDate.Date
                                      select new AppointmentViewModel
                                      {
                                          MaLich = lh.MaLich,
                                          HoTenBenhNhan = bn.HoTen,
                                          DiaChi = bn.DiaChi,
                                          GioiTinh = bn.GioiTinh,
                                          NgayGio = lh.NgayGio,
                                          TrieuChung = lh.TrieuChung,
                                          TrangThai = lh.TrangThai,
                                      }).ToListAsync();

            return View("Appointments", appointments.OrderBy(a => a.NgayGio).ToList());
        }

        [HttpPost]
        public async Task<IActionResult> UpdateAppointment(int id, string status)
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");

            var appointment = await _context.Set<LichHen>()
                .Include(l => l.BenhNhan)
                .Include(l => l.BacSi)
                .FirstOrDefaultAsync(l => l.MaLich == id);

            if (appointment == null)
            {
                TempData["Error"] = "Không tìm thấy lịch hẹn.";
                return RedirectToAction("Appointments");
            }

            var oldStatus = appointment.TrangThai;

            // ===================================================================
            // 🛑 KIỂM TRA: CHẶN CẬP NHẬT NẾU LỊCH HẸN ĐÃ QUÁ GIỜ HIỆN TẠI
            // ===================================================================
            if (appointment.NgayGio < DateTime.Now && oldStatus != status)
            {
                TempData["Error"] = "Không thể cập nhật trạng thái lịch hẹn đã quá thời gian.";
                return RedirectToAction("Appointments", new { date = appointment.NgayGio.ToString("yyyy-MM-dd") });
            }

            // Nếu trạng thái mới giống trạng thái cũ thì không làm gì cả
            if (oldStatus == status)
            {
                TempData["Warning"] = "Trạng thái lịch hẹn không thay đổi.";
                return RedirectToAction("Appointments", new { date = appointment.NgayGio.ToString("yyyy-MM-dd") });
            }


            bool isConfirmedNow = (oldStatus != "Đã xác nhận" && status == "Đã xác nhận");

            appointment.TrangThai = status;
            await _context.SaveChangesAsync();

            // ===================================================================
            // LOGIC GỬI EMAIL THÔNG BÁO TỚI BỆNH NHÂN SAU KHI CẬP NHẬT
            // ===================================================================

            string patientEmail = appointment.BenhNhan.Email;
            string patientName = appointment.BenhNhan.HoTen;
            string doctorName = appointment.BacSi.HoTen;
            string appointmentTime = appointment.NgayGio.ToString("HH:mm 'ngày' dd/MM/yyyy");

            if (string.IsNullOrEmpty(patientEmail))
            {
                TempData["Warning"] = $"Cập nhật trạng thái thành công ({status}), nhưng không thể gửi email vì bệnh nhân chưa có email.";
                return RedirectToAction("Appointments", new { date = appointment.NgayGio.ToString("yyyy-MM-dd") });
            }

            if (isConfirmedNow)
            {
                // 1. GỬI EMAIL XÁC NHẬN (CÓ QR)
                string qrBase64Image = null;
                try
                {
                    string qrData = $"Ma lich hen: {appointment.MaLich}\n" +
                                    $"Benh nhan: {patientName}\n" +
                                    $"Bac si: {doctorName}\n" +
                                    $"Thoi gian: {appointmentTime}";

                    qrBase64Image = GenerateQrCodeAsBase64(qrData);

                    await SendConfirmationEmailAsync(
                        patientEmail,
                        patientName,
                        doctorName,
                        appointmentTime,
                        qrBase64Image
                    );

                    TempData["Success"] = $"Cập nhật và gửi email XÁC NHẬN (có QR) đến {patientEmail} thành công!";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Cập nhật thành công nhưng gửi email XÁC NHẬN thất bại: {ex.Message}";
                }
            }
            else
            {
                // 2. GỬI EMAIL THÔNG BÁO TRẠNG THÁI KHÁC (KHÔNG CÓ QR)
                try
                {
                    await SendStatusUpdateEmailAsync(
                        patientEmail,
                        patientName,
                        doctorName,
                        appointmentTime,
                        status // Trạng thái mới (Chờ xác nhận, Đã hủy)
                    );

                    TempData["Success"] = $"Cập nhật trạng thái thành công và gửi email thông báo ({status}) đến {patientEmail}.";
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Cập nhật thành công nhưng gửi email thông báo trạng thái ({status}) thất bại: {ex.Message}";
                }
            }

            return RedirectToAction("Appointments", new { date = appointment.NgayGio.ToString("yyyy-MM-dd") });
        }


        // ===================================================================
        // QUẢN LÝ LỊCH LÀM VIỆC (WORK SCHEDULE)
        // ===================================================================
        [HttpGet]
        public async Task<IActionResult> WorkSchedule(DateTime? weekStart)
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");

            var today = DateTime.Today;
            var start = weekStart ?? today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);

            if (start.DayOfWeek == DayOfWeek.Sunday)
            {
                start = start.AddDays(-6);
            }

            var end = start.AddDays(6);

            var schedules = await _context.Set<LichLamViec>()
                .Where(l => l.MaBacSi == maBacSi && l.NgayLamViec >= start && l.NgayLamViec <= end)
                .ToListAsync();

            ViewBag.WeekStart = start;
            ViewBag.WeekEnd = end;

            return View("WorkSchedule", schedules);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateWorkSchedule(int Id, string Ngay, string GioBatDau, string GioKetThuc, string actionType)
        {
            if (!IsDoctorLoggedIn()) return RedirectToAction("Login");
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");

            DateTime ngayLamViec = DateTime.Parse(Ngay);

            // Ràng buộc: KHÔNG THỂ THAO TÁC VỚI LỊCH QUÁ KHỨ
            if (ngayLamViec.Date < DateTime.Today.Date)
            {
                TempData["Error"] = "Không thể chỉnh sửa hoặc thêm lịch làm việc trong quá khứ.";
                return RedirectToAction("WorkSchedule", new { weekStart = ngayLamViec.AddDays(-(int)ngayLamViec.DayOfWeek + (int)DayOfWeek.Monday).ToString("yyyy-MM-dd") });
            }

            TimeSpan gioBatDau = TimeSpan.Parse(GioBatDau);
            TimeSpan gioKetThuc = TimeSpan.Parse(GioKetThuc);

            var startOfWeek = ngayLamViec.AddDays(-(int)ngayLamViec.DayOfWeek + (int)DayOfWeek.Monday);


            if (actionType == "delete")
            {
                var schedule = await _context.Set<LichLamViec>().FirstOrDefaultAsync(l => l.MaLich == Id && l.MaBacSi == maBacSi);
                if (schedule != null)
                {
                    _context.Set<LichLamViec>().Remove(schedule);
                    TempData["Success"] = "Đã xóa lịch làm việc thành công!";
                }
            }
            else if (actionType == "add")
            {
                if (gioBatDau >= gioKetThuc)
                {
                    TempData["Error"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
                    return RedirectToAction("WorkSchedule", new { weekStart = startOfWeek.ToString("yyyy-MM-dd") });
                }

                var lich = new LichLamViec
                {
                    MaBacSi = maBacSi.Value,
                    NgayLamViec = ngayLamViec,
                    GioBatDau = gioBatDau,
                    GioKetThuc = gioKetThuc,
                    TrangThai = "Chờ xác nhận",
                    NgayTao = DateTime.Now
                };
                _context.Set<LichLamViec>().Add(lich);
                TempData["Success"] = "Đăng ký lịch làm việc thành công! Vui lòng chờ Admin duyệt.";
            }
            else if (actionType == "update")
            {
                if (gioBatDau >= gioKetThuc)
                {
                    TempData["Error"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
                    return RedirectToAction("WorkSchedule", new { weekStart = startOfWeek.ToString("yyyy-MM-dd") });
                }

                var schedule = await _context.Set<LichLamViec>().FirstOrDefaultAsync(l => l.MaLich == Id && l.MaBacSi == maBacSi);
                if (schedule != null)
                {
                    schedule.GioBatDau = gioBatDau;
                    schedule.GioKetThuc = gioKetThuc;
                    schedule.TrangThai = "Chờ xác nhận";
                    TempData["Success"] = "Cập nhật lịch làm việc thành công! Vui lòng chờ Admin duyệt lại.";
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("WorkSchedule", new { weekStart = startOfWeek.ToString("yyyy-MM-dd") });
        }


        // ===================================================================
        // QUẢN LÝ HỎI & ĐÁP (QA)
        // ===================================================================
        public IActionResult QA()
        {
            var questions = _context.Questions
                .Include(q => q.User)
                .Include(q => q.Doctor).ThenInclude(d => d.Khoa)
                .OrderByDescending(q => q.AnsweredAt)
                .ToList();

            ViewBag.Doctors = _context.BacSis.Include(b => b.Khoa).ToList();
            return View(questions);
        }

        [HttpPost]
        public IActionResult QA(int DoctorId, string Title, string Content)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "Vui lòng đăng nhập để đặt câu hỏi.";
                return RedirectToAction("QA");
            }
            if (DoctorId == 0)
            {
                TempData["Error"] = "Vui lòng chọn bác sĩ.";
                return RedirectToAction("QA");
            }
            if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Content))
            {
                TempData["Error"] = "Vui lòng nhập đầy đủ thông tin.";
                return RedirectToAction("QA");
            }

            // Assuming Question model structure is correct
            var question = new Question
            {
                UserId = userId.Value,
                DoctorId = DoctorId,
                Title = Title,
                Content = Content,
                Status = "Chờ trả lời",
                CreatedAt = DateTime.Now
            };
            _context.Questions.Add(question);
            _context.SaveChanges();

            TempData["Message"] = "Câu hỏi của bạn đã được gửi thành công!";
            return RedirectToAction("QA");
        }

        [HttpGet]
        public IActionResult Question()
        {
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");
            if (maBacSi == null)
            {
                return RedirectToAction("Login", "Doctor");
            }

            var questions = _context.Questions
                .Include(q => q.User)
                .Where(q => q.DoctorId == maBacSi)
                .OrderByDescending(q => q.CreatedAt)
                .ToList();

            return View(questions);
        }

        [HttpPost]
        public IActionResult Answer(int questionId, string answer)
        {
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");
            if (maBacSi == null)
                return RedirectToAction("Login");

            var question = _context.Questions.FirstOrDefault(q => q.Id == questionId && q.DoctorId == maBacSi);
            if (question == null)
            {
                TempData["Error"] = "Không tìm thấy câu hỏi.";
                return RedirectToAction("Question");
            }

            question.Answer = answer;
            question.Status = "Đã trả lời";
            question.AnsweredAt = DateTime.Now;
            _context.SaveChanges();

            TempData["Success"] = "Đã trả lời câu hỏi thành công!";
            return RedirectToAction("Question");
        }

        [HttpPost]
        public IActionResult DeleteQuestion(int questionId)
        {
            var maBacSi = HttpContext.Session.GetInt32("MaBacSi");
            if (maBacSi == null)
                return RedirectToAction("Login");

            var question = _context.Questions.FirstOrDefault(q => q.Id == questionId && q.DoctorId == maBacSi);
            if (question == null)
            {
                TempData["Error"] = "Không tìm thấy câu hỏi.";
                return RedirectToAction("Question");
            }

            _context.Questions.Remove(question);
            _context.SaveChanges();

            TempData["Success"] = "Đã xóa câu hỏi thành công!";
            return RedirectToAction("Question");
        }


        // ===================================================================
        // CÁC HÀM XỬ LÝ EMAIL/QR 
        // ===================================================================
        private string GenerateQrCodeAsBase64(string text)
        {
            try
            {
                QRCodeGenerator qrGenerator = new QRCodeGenerator();
                QRCodeData qrCodeData = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);

                PngByteQRCode qrCode = new PngByteQRCode(qrCodeData);
                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                return Convert.ToBase64String(qrCodeBytes);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"QR Code Generation Error (Base64): {ex.ToString()}");
                throw new Exception($"Không thể tạo mã QR dưới dạng Base64: {ex.Message}", ex);
            }
        }

        private async Task SendConfirmationEmailAsync(
            string toEmail,
            string patientName,
            string doctorName,
            string appointmentTime,
            string qrBase64Image)
        {
            try
            {
                var smtpUser = "hienquangtranht1@gmail.com";
                var smtpPass = "aigh nsyp dgyu emhc";
                var smtpHost = "smtp.gmail.com";
                var smtpPort = 587;

                string subject = "XAC NHAN LICH HEN KHAM BENH";
                string body = $@"
    <!DOCTYPE html>
    <html>
    <head>
        <meta charset='UTF-8'>
        <style>
            body {{ font-family: Arial, sans-serif; line-height: 1.6; background-color: #f4f4f4; }}
            .email-container {{ max-width: 600px; margin: 20px auto; background: white; border-radius: 10px; overflow: hidden; box-shadow: 0 2px 10px rgba(0,0,0,0.1); }}
            .header {{ background: linear-gradient(135deg, #0ea5e9, #0284c7); color: white; padding: 30px; text-align: center; }}
            .header h1 {{ margin: 0; font-size: 24px; }}
            .content {{ padding: 30px; }}
            .info-box {{ background: #f0f8ff; border-left: 5px solid #0ea5e9; padding: 15px; margin: 20px 0; border-radius: 5px; }}
            .info-box strong {{ color: #0284c7; }}
            .qr-section {{ text-align: center; padding: 20px; background: #f8fafc; border-radius: 10px; margin: 20px 0; }}
            .qr-section img {{ max-width: 250px; height: auto; border: 3px solid #0ea5e9; border-radius: 10px; }} 
            .footer {{ background: #f8fafc; padding: 20px; text-align: center; font-size: 14px; color: #64748b; }}
            .note {{ background: #fef3c7; border-left: 5px solid #f59e0b; padding: 15px; margin: 20px 0; border-radius: 5px; }}
        </style>
    </head>
    <body>
    <div class='email-container'>
        <div class='header'>
            <h1>🏥 FOUR ROCK HOSPITAL</h1>
            <p style='margin: 5px 0 0 0;'>Xác nhận lịch hẹn khám bệnh</p>
        </div>
        
        <div class='content'>
            <p>Kính gửi <strong>{patientName}</strong>,</p>
            
            <p>Lịch hẹn của quý khách tại <strong>Four Rock Hospital</strong> đã được <strong>Bác sĩ {doctorName}</strong> xác nhận thành công.</p>
            
            <div class='info-box'>
                <p style='margin: 5px 0;'><strong>📅 Thời gian khám:</strong> {appointmentTime}</p>
                <p style='margin: 5px 0;'><strong>👨‍⚕️ Bác sĩ phụ trách:</strong> {doctorName}</p>
            </div>
            
            <div class='note'>
                <strong>⚠️ Lưu ý quan trọng:</strong>
                <ul style='margin: 10px 0; padding-left: 20px;'>
                    <li>Vui lòng có mặt trước <strong>15 phút</strong></li>
                    <li>Mang theo mã QR bên dưới để check-in</li>
                    <li>Mang theo giấy tờ tùy thân và BHYT (nếu có)</li>
                </ul>
            </div>
            
            <div class='qr-section'>
                <h3 style='color: #0284c7; margin-top: 0;'>📱 Mã QR của bạn</h3>
                <p style='color: #64748b; font-size: 14px;'>Vui lòng xuất trình mã này tại quầy lễ tân</p>
                
                <img src='data:image/png;base64,{qrBase64Image}' alt='QR Code Lịch Hẹn' />
            </div>
            
            <p style='margin-top: 30px;'>Nếu có bất kỳ thắc mắc nào, vui lòng liên hệ với chúng tôi qua:</p>
            <p style='margin: 5px 0;'>📞 Hotline: <strong>1900-xxxx</strong></p>
            <p style='margin: 5px 0;'>📧 Email: <strong>support@fourrockhosp.vn</strong></p>
        </div>
        
        <div class='footer'>
            <p style='margin: 5px 0;'>Cảm ơn quý khách đã tin tưởng Four Rock Hospital</p>
            <p style='margin: 5px 0;'>© 2025 Four Rock Hospital. All rights reserved.</p>
        </div>
    </div>
</body>
</html>";

                using (var mailMessage = new MailMessage())
                {
                    mailMessage.From = new MailAddress(smtpUser, "Four Rock Hospital");
                    mailMessage.To.Add(toEmail);
                    mailMessage.Subject = subject;
                    mailMessage.Priority = MailPriority.High;

                    string htmlBody = body.Replace($"data:image/png;base64,{qrBase64Image}", "cid:qrImage");

                    var htmlView = AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, "text/html");

                    var qrBytes = Convert.FromBase64String(qrBase64Image);
                    var qrStream = new MemoryStream(qrBytes);
                    var linkedQr = new LinkedResource(qrStream, "image/png")
                    {
                        ContentId = "qrImage",
                        TransferEncoding = System.Net.Mime.TransferEncoding.Base64,
                        ContentType = { Name = "qr.png" }
                    };
                    htmlView.LinkedResources.Add(linkedQr);

                    mailMessage.AlternateViews.Add(htmlView);
                    mailMessage.IsBodyHtml = true;

                    using (var smtpClient = new SmtpClient(smtpHost, smtpPort))
                    {
                        smtpClient.Credentials = new NetworkCredential(smtpUser, smtpPass);
                        smtpClient.EnableSsl = true;
                        smtpClient.Timeout = 30000;
                        await smtpClient.SendMailAsync(mailMessage);
                    }

                    qrStream.Dispose();
                }

                Console.WriteLine($"Email sent successfully to {toEmail}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Email Error: {ex.ToString()}");
                throw;
            }
        }

        private async Task SendStatusUpdateEmailAsync(
            string toEmail,
            string patientName,
            string doctorName,
            string appointmentTime,
            string newStatus)
        {
            try
            {
                var smtpUser = "hienquangtranht1@gmail.com";
                var smtpPass = "aigh nsyp dgyu emhc";
                var smtpHost = "smtp.gmail.com";
                var smtpPort = 587;

                string subject = $"CẬP NHẬT TRẠNG THÁI LỊCH HẸN: {newStatus.ToUpper()}";

                string statusDetail = newStatus switch
                {
                    "Đã hủy" => $"Lịch hẹn của bạn vào lúc **{appointmentTime}** với Bác sĩ {doctorName} đã bị hủy. Vui lòng liên hệ bệnh viện để biết chi tiết.",
                    _ => $"Lịch hẹn của bạn vào lúc **{appointmentTime}** với Bác sĩ {doctorName} đã được cập nhật trạng thái thành **{newStatus}**."
                };

                string body = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <meta charset='UTF-8'>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; background-color: #f4f4f4; }}
                        .email-container {{ max-width: 600px; margin: 20px auto; background: white; border-radius: 10px; overflow: hidden; box-shadow: 0 2px 10px rgba(0,0,0,0.1); border-top: 5px solid #f59e0b; }}
                        .header {{ background: #f59e0b; color: white; padding: 20px; text-align: center; }}
                        .content {{ padding: 30px; }}
                        .info-box {{ background: #fffbeb; border-left: 5px solid #f59e0b; padding: 15px; margin: 20px 0; border-radius: 5px; }}
                        .footer {{ background: #f8fafc; padding: 20px; text-align: center; font-size: 14px; color: #64748b; }}
                    </style>
                </head>
                <body>
                <div class='email-container'>
                    <div class='header'>
                        <h1 style='margin: 0;'>⚠️ Cập Nhật Lịch Hẹn</h1>
                    </div>
                    
                    <div class='content'>
                        <p>Kính gửi <strong>{patientName}</strong>,</p>
                        
                        <div class='info-box'>
                            <p style='margin: 5px 0;'><strong>Trạng thái mới:</strong> <strong>{newStatus}</strong></p>
                            <p style='margin: 5px 0;'><strong>Thời gian hẹn:</strong> {appointmentTime}</p>
                            <p style='margin: 5px 0;'><strong>Bác sĩ:</strong> {doctorName}</p>
                        </div>

                        <p>{statusDetail}</p>
                        
                        <p style='margin-top: 30px;'>Xin cảm ơn.</p>
                    </div>
                    
                    <div class='footer'>
                        <p style='margin: 5px 0;'>Four Rock Hospital</p>
                    </div>
                </div>
                </body>
                </html>";

                using (var mailMessage = new MailMessage())
                {
                    mailMessage.From = new MailAddress(smtpUser, "Four Rock Hospital");
                    mailMessage.To.Add(toEmail);
                    mailMessage.Subject = subject;
                    mailMessage.IsBodyHtml = true;
                    mailMessage.Body = body;

                    using (var smtpClient = new SmtpClient(smtpHost, smtpPort))
                    {
                        smtpClient.Credentials = new NetworkCredential(smtpUser, smtpPass);
                        smtpClient.EnableSsl = true;
                        smtpClient.Timeout = 30000;
                        await smtpClient.SendMailAsync(mailMessage);
                    }
                }
            }
            catch (Exception ex)
            {
                throw;
            }
        }

        // CÁC PHƯƠNG THỨC KHÁC (GIỮ NGUYÊN)
        public IActionResult MedicalRecords(string search) { /* ... */ return View(); }
        public IActionResult AddOrUpdateMedicalRecord(string TenBenhNhan, DateTime NgayKham, string ChanDoan, string PhuongAnDieuTri) { /* ... */ return RedirectToAction("MedicalRecords"); }
        public IActionResult UpdateMedicalRecord(int MaHoSo, string ChanDoan, string PhuongAnDieuTri) { /* ... */ return RedirectToAction("MedicalRecords"); }
    }
}