using System.Diagnostics;
using System.Linq;
using BookinhMVC.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using System;
using System.Threading.Tasks;
using System.Collections.Generic; // Cần thêm namespace này

namespace BookinhMVC.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly BookingContext _context;

        private const int QA_FREE_LIMIT = 3;
        private const long QA_FEE_AMOUNT = 10000;

        public HomeController(ILogger<HomeController> logger, BookingContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            // Tải Bác sĩ nổi bật (logic hiện có)
            var doctors = await _context.BacSis
                .Include(b => b.Khoa)
                .OrderByDescending(b => b.MaBacSi)
                .Take(8)
                .ToListAsync();
            ViewBag.Doctors = doctors;

            // Tải Đánh giá (logic hiện có)
            var reviews = await _context.DanhGias
                .Include(r => r.BenhNhan)
                .Include(r => r.BacSi)
                .OrderByDescending(r => r.NgayDanhGia)
                .Take(3)
                .ToListAsync();
            ViewBag.Reviews = reviews;

            // ============== THÊM LOGIC TẢI BLOG TỪ CSDL ==============
            var latestArticles = await _context.Articles
                .Where(a => a.IsPublished) // Chỉ lấy bài đã xuất bản
                .Include(a => a.Category) // Lấy thông tin Danh mục
                .Include(a => a.Author) // Lấy thông tin Tác giả
                .OrderByDescending(a => a.PublishDate)
                .Take(3) // Lấy 3 bài mới nhất cho trang chủ
                .ToListAsync();
            ViewBag.Articles = latestArticles;
            // =========================================================

            return View();
        }

        // Action xem chi tiết Blog
        public async Task<IActionResult> ArticleDetail(string slug)
        {
            if (string.IsNullOrEmpty(slug))
            {
                return RedirectToAction("HospitalBlog");
            }

            var article = await _context.Articles
                .Include(a => a.Category)
                .Include(a => a.Author)
                .FirstOrDefaultAsync(a => a.Slug == slug && a.IsPublished);

            if (article == null)
            {
                return RedirectToAction("NotFound", "Home");
            }

            // Tăng lượt xem (ViewsCount)
            article.ViewsCount++;
            _context.Update(article);
            await _context.SaveChangesAsync();

            return View(article);
        }

        // Action hiển thị toàn bộ Blog (Giống như HospitalBlog hiện tại)
        public async Task<IActionResult> HospitalBlog()
        {
            var allArticles = await _context.Articles
                .Where(a => a.IsPublished)
                .Include(a => a.Category)
                .Include(a => a.Author)
                .OrderByDescending(a => a.PublishDate)
                .ToListAsync();

            // Bạn có thể dùng view này để hiển thị trang Blog List
            return View(allArticles);
        }

        public async Task<IActionResult> Reviews()
        {
            var allReviews = await _context.DanhGias
                .Include(r => r.BenhNhan)
                .Include(r => r.BacSi)
                .OrderByDescending(r => r.NgayDanhGia)
                .ToListAsync();

            return View(allReviews);
        }

        [HttpGet]
        public async Task<IActionResult> QA()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (userId.HasValue)
            {
                int totalQuestionsSent = await _context.Questions
                    .CountAsync(q => q.UserId == userId.Value);

                int remainingFreeQuestions = QA_FREE_LIMIT - totalQuestionsSent;

                ViewBag.QuestionsInQueue = totalQuestionsSent;
                ViewBag.CanAskFree = totalQuestionsSent < QA_FREE_LIMIT;

                ViewBag.QaFeeAmount = QA_FEE_AMOUNT;
                ViewBag.QaFreeLimit = QA_FREE_LIMIT;
                ViewBag.RemainingFreeQuestions = remainingFreeQuestions;
            }
            else
            {
                ViewBag.CanAskFree = false;
            }

            var doctors = await _context.BacSis.Include(b => b.Khoa).ToListAsync();

            var answeredQuestions = await _context.Questions
                .Include(q => q.User)
                .Include(q => q.Doctor)
                .Where(q => q.Status == "Đã trả lời")
                .OrderByDescending(q => q.AnsweredAt)
                .ToListAsync();

            ViewBag.Doctors = doctors;
            return View(answeredQuestions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QA(int DoctorId, string Title, string Content)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "Vui lòng đăng nhập để đặt câu hỏi.";
                return RedirectToAction("QA");
            }

            int totalQuestionsSent = await _context.Questions
                .CountAsync(q => q.UserId == userId.Value);

            if (totalQuestionsSent >= QA_FREE_LIMIT)
            {
                TempData["Error"] = $"Bạn đã đạt giới hạn {QA_FREE_LIMIT} câu hỏi miễn phí vĩnh viễn. Vui lòng thanh toán phí tư vấn để đặt câu hỏi tiếp theo.";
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

            var question = new Question
            {
                UserId = userId.Value,
                DoctorId = DoctorId,
                Title = Title,
                Content = Content,
                Status = "Chờ trả lời",
                CreatedAt = DateTime.Now,
                Answer = "",
                Category = ""
            };
            _context.Questions.Add(question);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Câu hỏi của bạn đã được gửi thành công và đang chờ bác sĩ trả lời.";
            return RedirectToAction("QA");
        }

        public IActionResult HospitalAbout() => View();
        // Giữ nguyên HospitalBlog() để định tuyến đến trang danh sách Blog
        // public IActionResult HospitalBlog() => View(); 
        public IActionResult Testing() => View();
        public IActionResult GeneralCheckup() => View();
        public IActionResult Cardiology()
        {
            var doctors = _context.BacSis.Include(b => b.Khoa).ToList();
            return View(doctors);
        }
        public IActionResult Contact() => View();
        public IActionResult Privacy() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

        // === ACTION DOCTORS ĐÃ SỬA LỖI LỌC DỮ LIỆU VÀ THÊM LOGIC NOT FOUND ===
        public IActionResult Doctors(string name, int departmentId = 0)
        {
            // 1. Khởi tạo truy vấn cơ bản
            var doctorsQuery = _context.BacSis.Include(b => b.Khoa).AsQueryable();

            // 2. Lọc theo Tên Bác sĩ (nếu có)
            if (!string.IsNullOrWhiteSpace(name))
            {
                string searchName = name.ToLower().Trim();
                doctorsQuery = doctorsQuery.Where(d => d.HoTen.ToLower().Contains(searchName));
            }

            // 3. Lọc theo Khoa (nếu departmentId > 0)
            if (departmentId > 0)
            {
                doctorsQuery = doctorsQuery.Where(d => d.MaKhoa == departmentId);
            }

            // 4. Thực thi truy vấn và lấy kết quả
            var filteredDoctors = doctorsQuery.ToList();

            // 🛑 KIỂM TRA: CHUYỂN HƯỚNG NẾU KHÔNG CÓ KẾT QUẢ
            if (filteredDoctors == null || !filteredDoctors.Any())
            {
                return RedirectToAction("NotFound", "Home");
            }

            // 5. Chuẩn bị dữ liệu cho View
            var departments = _context.Khoas.ToList();
            ViewBag.Departments = departments;
            ViewBag.SearchName = name;
            ViewBag.SelectedDepartment = departmentId;

            // 6. Trả về View với danh sách bác sĩ đã lọc
            return View(filteredDoctors);
        }
        // =====================================================================

        public IActionResult NotFound()
        {
            Response.StatusCode = 404;
            return View();
        }
    }
}