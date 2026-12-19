# Hệ thống xếp hàng dịch vụ sinh viên — V1 và V2

Giao diện xếp hàng truyền thống dành cho sinh viên, được xây dựng bằng ASP.NET Core MVC, ASP.NET Core Identity, Entity Framework Core và SQL Server.
V2 hoạt động song song với V1 và sử dụng chung tài khoản, dịch vụ, phiếu xếp hàng cùng các phép tính xếp hàng cốt lõi.

## Yêu cầu

- .NET 8 SDK
- SQL Server or SQL Server LocalDB

The default connection string in `appsettings.json` uses `(localdb)\MSSQLLocalDB`. Override `ConnectionStrings:DefaultConnection` for another SQL Server. For example, set the environment variable `ConnectionStrings__DefaultConnection` to your SQL Server connection string.

## Chạy ứng dụng

Từ thư mục gốc của kho mã:

```powershell
dotnet restore
dotnet run
```

Ứng dụng tạo schema cơ sở dữ liệu ban đầu khi khởi động và thêm năm bản ghi dịch vụ mẫu khi bảng Services trống. Đăng ký tài khoản sinh viên từ trang chủ hoặc đăng nhập bằng tài khoản hiện có. Mật khẩu được ASP.NET Core Identity quản lý và không bao giờ được lưu dưới dạng văn bản thuần túy.

Chạy các kiểm thử tự động cho dịch vụ xếp hàng bằng lệnh:

```powershell
dotnet test .\CRPV1.Tests\CRPV1.Tests.csproj
```

Kiểm thử đơn vị cho hàng đợi/dịch vụ sử dụng cơ sở dữ liệu SQLite trong bộ nhớ. Kiểm thử trình duyệt sử dụng cơ sở dữ liệu SQL Server LocalDB riêng, được tạo và xóa sau mỗi lần chạy.

Để chạy kiểm thử quy trình trình duyệt bằng Playwright, hãy đảm bảo SQL Server LocalDB đã được cài đặt và khởi động, sau đó cài Chromium một lần:

```powershell
SqlLocalDB.exe start MSSQLLocalDB
dotnet build .\CRPV1.BrowserTests\CRPV1.BrowserTests.csproj
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\CRPV1.BrowserTests\bin\Debug\net8.0\playwright.ps1 install chromium
dotnet test .\CRPV1.BrowserTests\CRPV1.BrowserTests.csproj
```

Kiểm thử trình duyệt khởi động ứng dụng trên một cổng cục bộ còn trống, sử dụng cơ sở dữ liệu có tên riêng, xác minh đăng ký, tạo hàng đợi, xử lý phiếu trùng, cài đặt khả năng truy cập, gọi thông báo bằng giọng nói, các tác vụ nghiên cứu tương ứng V1/V2 và việc xuất dữ liệu giả danh; sau đó chỉ xóa cơ sở dữ liệu kiểm thử đó.

## Điều hướng sinh viên

Sau khi đăng nhập, thanh điều hướng và bảng điều khiển liên kết đến Dịch vụ sinh viên, Hàng đợi của tôi, Thông báo, Lịch sử hàng đợi, Cài đặt khả năng truy cập và Tác vụ nghiên cứu. Không có bảng điều khiển Nhân viên hoặc Quản trị viên.
V1 vẫn nằm tại `/Dashboard` và các route truyền thống `/Student/*`. Các trang V2 hỗ trợ khả năng truy cập và thích ứng sử dụng `/V2` (ví dụ `/V2/Dashboard`, `/V2/Services`, `/V2/MyQueue` và `/V2/Accessibility`). Dùng nút chuyển giao diện trên thanh điều hướng để chuyển đổi giữa các phiên bản.

## Quy tắc dữ liệu và hàng đợi

`ApplicationDbContext` bao gồm người dùng ASP.NET Identity cùng các bản ghi dịch vụ, phiếu xếp hàng, thông báo, tùy chọn khả năng truy cập, lần thực hiện tác vụ và đánh giá khả năng sử dụng. Mỗi sinh viên chỉ có tối đa một phiếu Waiting hoặc Called. Dịch vụ xác thực quy tắc này và cơ sở dữ liệu có unique index đã lọc để bảo vệ chống xung đột đồng thời.

Số thứ tự sử dụng tiền tố và dãy số hằng ngày theo từng dịch vụ (ví dụ `A001`). Thời gian chờ dự kiến được tính bằng số phiếu đang hoạt động phía trước nhân với thời gian phục vụ trung bình của dịch vụ đã chọn. Dashboard và My Queue sử dụng cùng phép tính tại thời điểm chụp này. Thông báo được lưu khi phiếu được tạo hoặc hủy, không được tạo ngẫu nhiên.
Năm giá trị thời gian phục vụ ban đầu là giả định dùng cho seed/kiểm thử, không phải dự đoán được đo lường; hãy thay đổi chúng trong bảng Services khi có giá trị trung bình đã đo/cấu hình.

V2 suy ra cảnh báo thích ứng hiện tại từ trạng thái phiếu đang hoạt động và vị trí trong hàng; các cảnh báo suy ra này không được thêm vào lịch sử thông báo sau mỗi lần truy cập trang. Quy tắc: có từ 5 người phía trước trở lên -> "Hàng đợi của bạn vẫn còn khá xa"; có 2 hoặc 3 người phía trước -> "Bạn sắp đến lượt. Vui lòng sẵn sàng"; Called -> đến quầy đã cấu hình. Nếu chưa cấu hình quầy, văn bản sẽ nêu rõ chưa cấu hình quầy cụ thể.

Đối với kịch bản trì hoãn kiểm thử được xác định rõ, hãy đặt `QueueSimulation:DelayMinutes` (0–240) trong cấu hình. Độ trễ này ảnh hưởng đến thời gian chờ dự kiến dùng chung cho V1 và V2, đồng thời được gắn nhãn là kịch bản kiểm thử trong cả hai giao diện. Nó cũng bật cảnh báo trì hoãn hàng đợi của V2. Chưa triển khai xử lý hàng đợi phía Nhân viên hoặc phân công quầy thực tế. Có thể đặt `QueueSimulation:CounterLabel` khi kịch bản đã cấu hình quầy; mặc định để trống và không tự nhận là "Quầy 3".

## Quy trình tác vụ thử nghiệm

Tác vụ nghiên cứu cung cấp cùng năm mục tiêu tác vụ cho cả hai phiên bản giao diện, ghi lại thời điểm bắt đầu/hoàn thành tác vụ và các lỗi định trước được ghi nhận rõ ràng, đồng thời lưu đánh giá khả năng sử dụng sau tương tác và nhận xét tùy chọn của người tham gia cùng nhãn V1/V2. Nhật ký sự kiện ghi lại việc bắt đầu/hoàn thành/lỗi của tác vụ, lựa chọn dịch vụ, kết quả yêu cầu phiếu, lượt xem thông tin hàng đợi, lưu tùy chọn, hủy và đánh giá khả năng sử dụng. Các dòng nghiên cứu mới sử dụng mã định danh người tham gia/phiên ngẫu nhiên từ cookie HttpOnly được bảo vệ; không lưu ID tài khoản sinh viên. Dữ liệu CSV xuất ra chỉ thuộc phiên nghiên cứu của trình duyệt hiện tại và loại trừ email tài khoản cùng nhận xét dạng văn bản tự do. Các ID là giả danh, không đảm bảo ẩn danh nếu nhà nghiên cứu kết hợp dữ liệu xuất với thông tin bên ngoài.

## Giới hạn / bước tích hợp tiếp theo

- Không nằm trong phạm vi giao diện xử lý hàng đợi cho nhân viên hoặc luồng dữ liệu quầy trực tiếp. Các phiếu mới tạo vẫn ở trạng thái Waiting; Current Number là “Chưa thông báo” cho đến khi một phiếu Called được thành phần xử lý trong tương lai ghi nhận. Giao diện chỉ hướng dẫn sinh viên đến quầy khi trạng thái là Called.
- Nhà nghiên cứu/người tham gia nhập lỗi tác vụ bằng điều khiển “Ghi nhận lỗi tác vụ quan sát được”; ứng dụng không tự suy ra lỗi từ việc điều hướng.
- V1 giữ bố cục thông thường; V2 bổ sung cỡ chữ Extra Large, độ tương phản cao và tùy chọn thông báo bằng giọng nói mà không áp dụng các class riêng của V2 cho trang V1. Thao tác bàn phím sử dụng điều khiển biểu mẫu gốc và kiểu focus hiển thị rõ. Đây không phải tuyên bố về việc tuân thủ WCAG.
- Khi khởi động, ứng dụng áp dụng các migration EF Core đã được rà soát. Nếu phát hiện schema V1 cũ hoàn chỉnh được tạo bằng `EnsureCreated` nhưng không có lịch sử migration, ứng dụng thêm các cột V2 còn thiếu, ghi migration ban đầu làm mốc nền và áp dụng các migration tiếp theo. Hãy sao lưu cơ sở dữ liệu hiện có trước lần khởi động đầu tiên sau thay đổi này: migration bảo mật sẽ gán ID người tham gia/phiên ngẫu nhiên cho các dòng nghiên cứu cũ và xóa giá trị StudentId cũ. Nó không xóa bản ghi hàng đợi hoặc identity.
- Mã định danh người tham gia/phiên là ID ngẫu nhiên giả danh được lưu trong cookie bảo vệ và không ánh xạ trực tiếp đến ID tài khoản trong các dòng nghiên cứu. Cần cookie trình duyệt để truy cập các lần thực hiện và dữ liệu xuất của phiên đó; xóa cookie khiến không thể tiếp tục phiên giả danh trước đây.
- Tự động hóa trình duyệt bao phủ quy trình sinh viên V2 chính bằng Chromium. Kiểm thử công nghệ hỗ trợ được thực hiện riêng; các kiểm thử không chứng nhận tuân thủ WCAG hoặc xác minh đầu ra âm thanh qua loa/tai nghe.
- Chưa triển khai xử lý phía Nhân viên, luồng dữ liệu quầy theo thời gian thực hoặc phát hiện trì hoãn thực tế. Kịch bản kiểm thử phải cấu hình rõ độ trễ/quầy; chúng không phải dữ liệu vận hành trực tiếp.
