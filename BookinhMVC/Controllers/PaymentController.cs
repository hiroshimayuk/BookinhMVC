using BookinhMVC.Models;
using BookinhMVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http; // Cần thiết cho HttpContext.Session
using System.Linq; // Cần thiết cho Where/OrderByDescending

namespace BookinhMVC.Controllers
{
    // Giả sử Controller này được dùng cho các hoạt động thanh toán chung
    public class PaymentController : Controller
    {
        private readonly IMomoService _momoService;
        // private readonly IVnPayService _vnPayService; // Giữ lại nếu cần
        private readonly BookingContext _context;

        public PaymentController(IMomoService momoService, BookingContext context) 
        {
            _momoService = momoService;
            _context = context; 
        }

        // 1. Action tạo URL thanh toán
        [HttpPost]
        [Route("CreatePaymentUrl")]
        public async Task<IActionResult> CreatePaymentUrl(OrderInfoModel model)
        {
            if (model.Amount <= 0)
            {
                return BadRequest("Số tiền thanh toán không hợp lệ.");
            }

            var response = await _momoService.CreatePaymentAsync(model);

            if (!string.IsNullOrEmpty(response.PayUrl))
            {
                return Redirect(response.PayUrl);
            }

            return View("PaymentFailed", new MomoExecuteResponseModel
            {
                OrderInfo = model.OrderInfo,
                ErrorCode = response.ErrorCode.ToString(),
                FullName = model.FullName,
                Amount = model.Amount.ToString()
            });
        }

        // 2. Action xử lý Callback từ MoMo (ReturnUrl)
        [HttpGet]
        [Route("/Checkout/PaymentCallBack")]
        public IActionResult PaymentCallBack()
        {
            var response = _momoService.PaymentExecuteAsync(HttpContext.Request.Query);

            if (response.ErrorCode == "0")
            {
                // TODO: Cập nhật cơ sở dữ liệu (DB)
                ViewBag.Message = "Thanh toán MoMo thành công!";
                return View("PaymentSuccess", response);
            }
            else
            {
                ViewBag.Message = "Thanh toán MoMo thất bại hoặc bị hủy.";
                return View("PaymentFailed", response);
            }
        }

        // 3. Action xử lý Notify từ MoMo (NotifyUrl) - Server-to-Server
        [HttpPost]
        [Route("/Checkout/MomoNotify")]
        public IActionResult MomoNotify()
        {
            // TODO: Lấy dữ liệu từ Request Body, Xác thực Signature, cập nhật DB
            return NoContent();
        }
        
        // 4. Action Lịch sử Giao dịch
        [HttpGet]
        public IActionResult TransactionHistory()
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            // 1. Kiểm tra đăng nhập
            if (userId == null)
            {
                TempData["Error"] = "Vui lòng đăng nhập để xem lịch sử giao dịch.";
                return RedirectToAction("Login", "User");
            }

            // 2. Lấy tất cả giao dịch của người dùng hiện tại
            // SỬA LỖI CS1061: Thay t.UserId bằng t.MaBenhNhan
            var transactions = _context.GiaoDichThanhToan
                .Where(t => t.MaBenhNhan == userId.Value) 
                // SỬA LỖI CS1061: Thay t.ThoiGianGiaoDich bằng t.NgayGiaoDich
                .OrderByDescending(t => t.NgayGiaoDich) 
                .ToList();

            return View(transactions);
        }
    }
}