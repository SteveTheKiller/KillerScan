/* Linked into the native build, so it also runs on Debian 12 and Ubuntu 22.04 when it is built on something newer.
   glibc 2.38 gave fmod and fmodf a new version, and linking there ties the app to it. Every x64 glibc still has
   the first version, with the same results, so calls to the two go there. The project file passes the --wrap
   options that send them here. */
__asm__(".symver first_fmod, fmod@GLIBC_2.2.5");
__asm__(".symver first_fmodf, fmodf@GLIBC_2.2.5");
double first_fmod(double x, double y);
float first_fmodf(float x, float y);
double __wrap_fmod(double x, double y) { return first_fmod(x, y); }
float __wrap_fmodf(float x, float y) { return first_fmodf(x, y); }
