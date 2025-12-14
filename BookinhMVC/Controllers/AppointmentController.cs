using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BookinhMVC.Models;
using System.Globalization;
using System.Threading.Tasks; // Đảm bảo đã có
using System.Linq; // Đảm bảo đã có
using Microsoft.AspNetCore.Http; // Đảm bảo đã có
using System; // Đảm bảo đã có

namespace BookinhMVC.Controllers
{
    public class AppointmentController : Controller
    {
        private readonly BookingContext _context;
        public AppointmentController(BookingContext context) => _context = context;

        // [HttpGet] Book (Giữ nguyên)
        [HttpGet]
        public async Task<IActionResult> Book(int? selectedDoctorId = null)
        {
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.SelectedDoctorId = selectedDoctorId ?? 0;

            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId != null)
            {
                var patient = await _context.BenhNhans.FindAsync(userId.Value);
                ViewBag.PatientPhone = patient?.SoDienThoai ?? "";
                ViewBag.PatientEmail = patient?.Email ?? "";
            }
            else
            {
                ViewBag.PatientPhone = "";
                ViewBag.PatientEmail = "";
            }
            return View();
        }

        // [HttpGet] GetAvailableDates (Giữ nguyên)
        [HttpGet]
        public async Task<JsonResult> GetAvailableDates(int doctorId)
        {
            // ... (Logic đã có, không thay đổi) ...
            var dates = await _context.LichLamViecs
                .Where(l => l.MaBacSi == doctorId && l.TrangThai == "Đã xác nhận" && l.NgayLamViec >= DateTime.Today)
                .Select(l => l.NgayLamViec.Date)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            return Json(dates);
        }

        // [HttpGet] GetAvailableTimes (Giữ nguyên)
        [HttpGet]
        public async Task<JsonResult> GetAvailableTimes(int doctorId, string date)
        {
            // ... (Logic đã có, không thay đổi) ...
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime selectedDate))
            {
                return Json(new { times = new List<string>() });
            }

            var workSchedules = await _context.LichLamViecs
                .Where(lv => lv.MaBacSi == doctorId &&
                            lv.NgayLamViec.Date == selectedDate.Date &&
                            lv.TrangThai == "Đã xác nhận")
                .OrderBy(lv => lv.GioBatDau)
                .ToListAsync();

            if (!workSchedules.Any())
            {
                return Json(new { times = new List<string>() });
            }

            var bookedTimes = await _context.LichHens
                .Where(l => l.MaBacSi == doctorId &&
                            l.NgayGio.Date == selectedDate.Date &&
                            l.TrangThai != "Đã hủy")
                .Select(l => l.NgayGio.TimeOfDay)
                .ToHashSetAsync();

            var availableTimes = new List<string>();
            foreach (var schedule in workSchedules)
            {
                var start = schedule.GioBatDau;
                var end = schedule.GioKetThuc;

                for (var t = start; t < end; t = t.Add(TimeSpan.FromMinutes(30)))
                {
                    bool isBooked = bookedTimes.Contains(t);
                    if (!isBooked)
                    {
                        availableTimes.Add(t.ToString(@"hh\:mm"));
                    }
                }
            }
            return Json(new { times = availableTimes.Distinct().OrderBy(s => s) });
        }

        // [HttpPost] Book (Giữ nguyên)
        [HttpPost]
        public async Task<IActionResult> Book(int selectedDoctorId, string selectedDate, string selectedTime, string symptoms)
        {
            // ... (Logic đặt lịch đã có) ...
            ViewBag.Doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();
            ViewBag.SelectedDoctorId = selectedDoctorId;

            int? selectedPatientId = HttpContext.Session.GetInt32("UserId");

            if (selectedDoctorId == 0 || selectedPatientId == null || string.IsNullOrEmpty(selectedDate) || string.IsNullOrEmpty(selectedTime))
            {
                ViewBag.Message = "Vui lòng điền đầy đủ thông tin và đăng nhập.";
                return View();
            }

            DateTime date;
            try
            {
                date = DateTime.ParseExact(selectedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch
            {
                ViewBag.Message = "Ngày không hợp lệ.";
                return View();
            }

            TimeSpan time;
            try
            {
                time = TimeSpan.Parse(selectedTime);
            }
            catch
            {
                ViewBag.Message = "Giờ không hợp lệ.";
                return View();
            }

            var appointmentDateTime = date.Date.Add(time);

            // Kiểm tra trùng lịch
            var exists = await _context.LichHens.AnyAsync(l =>
                l.MaBacSi == selectedDoctorId &&
                l.NgayGio == appointmentDateTime &&
                l.TrangThai != "Đã hủy");
            if (exists)
            {
                ViewBag.Message = "Thời gian này đã có lịch hẹn. Vui lòng chọn thời gian khác.";
                return View();
            }

            var appointment = new LichHen
            {
                MaBenhNhan = selectedPatientId.Value,
                MaBacSi = selectedDoctorId,
                NgayGio = appointmentDateTime,
                TrieuChung = symptoms,
                TrangThai = "Chờ xác nhận"
            };

            _context.LichHens.Add(appointment);
            await _context.SaveChangesAsync();
            ViewBag.Message = "Đặt lịch thành công! Vui lòng chờ xác nhận.";
            return View();
        }


        // =================================================================
        // HÀM MỚI: XỬ LÝ ĐẶT LỊCH
        // =================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(int doctorId, int diemDanhGia, string nhanXet)
        {
            int? patientId = HttpContext.Session.GetInt32("UserId");

            if (patientId == null || doctorId == 0)
            {
                TempData["ReviewMessage"] = "Vui lòng đăng nhập và chọn bác sĩ hợp lệ.";
                return RedirectToAction("Book", new { selectedDoctorId = doctorId });
            }

            if (diemDanhGia < 1 || diemDanhGia > 5 || string.IsNullOrEmpty(nhanXet))
            {
                TempData["ReviewMessage"] = "Vui lòng chọn điểm từ 1-5 và nhập nội dung nhận xét.";
                return RedirectToAction("Book", new { selectedDoctorId = doctorId });
            }

            // Kiểm tra xem bệnh nhân đã từng đánh giá bác sĩ này chưa (tùy theo logic bạn muốn)
            // Hoặc giới hạn mỗi bệnh nhân chỉ được đánh giá 1 lần

            var review = new DanhGia
            {
                MaBacSi = doctorId,
                MaBenhNhan = patientId.Value,
                DiemDanhGia = diemDanhGia,
                NhanXet = nhanXet,
                NgayDanhGia = DateTime.Now
            };

            _context.DanhGias.Add(review);
            await _context.SaveChangesAsync();

            TempData["ReviewMessage"] = "Cảm ơn bạn đã gửi đánh giá! Phản hồi của bạn đã được ghi nhận.";
            return RedirectToAction("Book", new { selectedDoctorId = doctorId });
        }
    }
}