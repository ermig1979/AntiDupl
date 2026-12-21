# Replaces vcpkg's built-in x64-windows-static (src/vcpkg.json lists this
# folder in "overlay-triplets").
#
# Builds the libraries with toolset v143, the one the projects use. On a
# machine with Visual Studio 2026, vcpkg would otherwise pick v145: then the
# v143 link fails (unresolved __std_min_element_1u and similar), and if the
# project is built with v145 too, AntiDupl.dll fails to load (error 1114)
# on a CPU without AVX-512: MSVC 14.52 compiles Simd's vector constants
# (SimdConst.h) as dynamic initializers, which run AVX-512 (and AVX2) code
# at load whatever the CPU.
set(VCPKG_TARGET_ARCHITECTURE x64)
set(VCPKG_CRT_LINKAGE static)
set(VCPKG_LIBRARY_LINKAGE static)
set(VCPKG_PROVIDED_FORTRAN ON)
set(VCPKG_PLATFORM_TOOLSET v143)
