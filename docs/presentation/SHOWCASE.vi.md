<p align="center"><img src="images/banner-vi.png" alt="HiTechCloud cho Visual Studio"></p>

# Showcase: HiTechCloud cho Visual Studio

[English](SHOWCASE.md) · **Tiếng Việt** · [Về README](../../README.vi.md)

Tài khoản HiTechCloud và cấu hình MCP cho Copilot ngay trong Visual Studio.

Tải về: [PowerPoint](hitechcloud-visualstudio-vi.pptx) · [PDF](hitechcloud-visualstudio-vi.pdf)

## Việc tài khoản ngay cạnh solution

| Trước đây | Với dự án này |
| --- | --- |
| Mỗi câu hỏi về tài khoản lại phải mở trình duyệt | Trình quản lý HiTechCloud nằm ngay trong IDE |
| Cất token API trong tệp văn bản | DPAPI mã hoá token theo tài khoản Windows |
| Đoán xem Copilot đọc tệp .mcp.json nào | Chọn mọi solution, chỉ mình bạn, hoặc dùng chung |

## Tiện ích thêm những gì

<img src="images/features-vi.png" alt="Cửa sổ quản lý; Đăng nhập mã hoá; Gọi User API; MCP cho Copilot; Hai ngôn ngữ; Chỉ nhận đường dẫn">

## Kết nối Copilot

<img src="images/flow-vi.png" alt="Chạy lệnh → Chọn tệp → Xác thực → Chế độ Agent">

## Mã nguồn được chia thế nào

| Thành phần | Nhiệm vụ |
| --- | --- |
| src/HiTechCloud.Core | Client User API, thử lại, đăng nhập 2FA và ghép MCP, không phụ thuộc IDE |
| src/HiTechCloud.VisualStudio | Cửa sổ công cụ, lệnh và kho DPAPI |
| tests/HiTechCloud.Core.Tests | Unit test chạy trên Windows, Linux và macOS |

## Cài và đăng nhập

1. Tải tệp .vsix và đối chiếu SHA256SUMS.txt
2. Đóng Visual Studio rồi chạy trình cài
3. Tạo token cá nhân và dán ở mục Đăng nhập
4. Mở Trình quản lý HiTechCloud

```bash
# install: double-click hitechcloud-visualstudio-<version>.vsix
#   View > Other Windows > HiTechCloud Explorer

# core tests on any OS
dotnet test tests/HiTechCloud.Core.Tests

# build the extension on Windows
cd src/HiTechCloud.VisualStudio
msbuild /restore /p:Configuration=Release
```

## Điều cần biết

- **Chưa có trên Marketplace.** Tải từ GitHub Releases
- **Không ghi vào tệp có chú thích.** Tiện ích đưa mục MCP để bạn tự dán thay vì ghi lại tệp
- **Chỉ cho Windows.** Hệ khác dùng tiện ích riêng cho Visual Studio Code

## Xem trước bài giới thiệu

[<img src="images/deck-vi.png" alt="Xem trước bài giới thiệu">](hitechcloud-visualstudio-vi.pdf)
