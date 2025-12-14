using BookinhMVC.Models;
using BookinhMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies; // Thêm nếu muốn dùng Cookie Auth

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddHttpClient();

// Add DbContext with SQL Server
builder.Services.AddDbContext<BookingContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

// BỔ SUNG: Cấu hình Cookie Authentication (Nếu bạn muốn trạng thái đăng nhập DUY TRÌ sau khi restart)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "FourRockAuth";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.LoginPath = "/User/Login";
        options.SlidingExpiration = true;
    });


// Add session support
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.Configure<MomoOptionModel>(builder.Configuration.GetSection("MomoAPI"));
builder.Services.AddScoped<IMomoService, MomoService>();
// Add HttpContextAccessor for Session access
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// Seed default admin and CSKH accounts
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BookingContext>();
    var passwordHasher = new PasswordHasher<NguoiDung>();

    try
    {
        // Ensure database is created
        db.Database.EnsureCreated();

        // Seed admin account if not exists
        if (!db.NguoiDungs.Any(u => u.TenDangNhap == "admin"))
        {
            var admin = new NguoiDung
            {
                TenDangNhap = "admin",
                VaiTro = "Admin",
                NgayTao = DateTime.Now
            };
            admin.MatKhau = passwordHasher.HashPassword(admin, "admin123456");
            db.NguoiDungs.Add(admin);
            db.SaveChanges();
            Console.WriteLine("✅ Admin account created successfully!");
        }

        // Seed CSKH account if not exists
        if (!db.CsKhs.Any(u => u.Username == "cskh1"))
        {
            db.CsKhs.Add(new CsKh
            {
                Username = "cskh1",
                Password = "cskh123456",
                FullName = "Chăm sóc khách hàng",
                Email = "cskh1@fourrock.com",
                Phone = "0123456789",
                CreatedAt = DateTime.Now
            });
            db.SaveChanges();
            Console.WriteLine("✅ CSKH account created successfully!");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Error during seeding: {ex.Message}");
    }
}

// Configure the HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

// Add middleware to bypass ngrok warning
app.Use(async (context, next) =>
{
    // Bypass ngrok browser warning
    if (!context.Request.Headers.ContainsKey("ngrok-skip-browser-warning"))
    {
        context.Request.Headers["ngrok-skip-browser-warning"] = "true";
    }
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();

// Middleware Authentication và Authorization phải nằm sau UseRouting
app.UseRouting();

// SỬ DỤNG AUTHENTICATION ĐỂ ĐĂNG NHẬP DÙNG COOKIE
app.UseAuthentication();
app.UseAuthorization();

// IMPORTANT: UseSession must come before UseRouting
app.UseSession();


// Map routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapControllers(); // For API routes

app.MapRazorPages();

Console.WriteLine("🚀 Application started successfully!");
app.Run();