# VM 轮廓匹配原生库

独立目标 `ContourMatchVMNative.dll` 由用户提供的 C++ 算法、C 线程实现和 x64 MASM 数值核心构建。它导出 `CContourMatchVM` 的 C++ 接口，以及 WinForms 调用的 `sm_*` C 接口。

在 Visual Studio 2022 x64 开发环境中，从仓库根目录运行：

```powershell
cmake -S Native/ContourMatchVMSource -B artifacts/ContourMatchVMValidation/native-build -G 'Visual Studio 17 2022' -A x64 -DOPENCV_WINDOWS_ROOT='<OpenCV 4.8 Windows SDK 的 build 目录>'
cmake --build artifacts/ContourMatchVMValidation/native-build --config Release
```

也可以通过 `OpenCV_DIR` 指定带有完整 CMake 包配置的 x64 SDK。产物位于构建目录的 `bin`。使用 OpenCV 4.8 Windows 动态包构建时，客户端需将 `opencv_world480.dll` 与新库一起部署，并提供 x64 Visual C++ 运行库。C++ 调用方应使用相同的 OpenCV SDK 和动态运行库。

更新原生库时，将新建的 DLL 复制到 `Native/ContourMatchVMRuntime`，再构建主工程的 `Release|x64`。主工程自动将新库、OpenCV 依赖及其许可证复制到 `bin/x64/Release`，与主程序同目录。第一版和第二版模板继续加载 `NewContourMatchNative.dll`。
