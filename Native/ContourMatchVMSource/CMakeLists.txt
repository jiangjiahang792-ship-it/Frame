cmake_minimum_required(VERSION 3.21)
project(ContourMatchVMNative LANGUAGES C CXX ASM_MASM)

if(NOT MSVC OR NOT CMAKE_VS_PLATFORM_NAME STREQUAL "x64")
    message(FATAL_ERROR "请使用 Visual Studio x64 生成器构建。")
endif()

# 支持只包含头文件及导入库的 Windows OpenCV 分发包。
set(OPENCV_WINDOWS_ROOT "" CACHE PATH "Windows OpenCV SDK build directory")
if(OPENCV_WINDOWS_ROOT)
    find_library(OPENCV_WORLD_LIBRARY NAMES opencv_world480
        PATHS "${OPENCV_WINDOWS_ROOT}/x64/vc16/lib" NO_DEFAULT_PATH REQUIRED)
    add_library(ContourVmOpenCV INTERFACE)
    target_include_directories(ContourVmOpenCV INTERFACE "${OPENCV_WINDOWS_ROOT}/include")
    target_link_libraries(ContourVmOpenCV INTERFACE "${OPENCV_WORLD_LIBRARY}")
    set(OpenCV_LIBS ContourVmOpenCV)
else()
    find_package(OpenCV CONFIG REQUIRED COMPONENTS core imgproc)
endif()
# 线程实现保持 C 编译，数值核心由 MASM 编译。
add_library(ContourMatchVMNative SHARED
    CContourMatchVM.cpp ContourThreads.c ContourPatMatchNative.asm
    ../NewContourMatchSource/native/src/ShapeMatchNative.cpp)
# 复用旧 C 接口的结构和缓冲区处理，使用本目录的 VM 算法适配器。
target_include_directories(ContourMatchVMNative PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}" ../NewContourMatchSource/native/include)
target_compile_features(ContourMatchVMNative PRIVATE cxx_std_17)
target_compile_definitions(ContourMatchVMNative PRIVATE
    "$<$<COMPILE_LANGUAGE:CXX>:CONTOUR_MATCH_VM_EXPORTS;SHAPEMATCH_NATIVE_EXPORTS>")
target_compile_options(ContourMatchVMNative PRIVATE
    $<$<COMPILE_LANGUAGE:C,CXX>:/utf-8>)
target_link_libraries(ContourMatchVMNative PRIVATE ${OpenCV_LIBS})
set_target_properties(ContourMatchVMNative PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/bin")
