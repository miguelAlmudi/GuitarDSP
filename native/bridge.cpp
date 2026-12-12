// GuitarDSP C ABI. All handles are owned and used by a single audio thread.
#include <NAM/get_dsp.h>
#include <NAM/activations.h>
#include <immintrin.h>
#include <mutex>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <stdexcept>

#define API extern "C" __declspec(dllexport)
struct Model {
  std::unique_ptr<nam::DSP> dsp;
  int maxBlock;
};
static void error(char* dst, int size, const char* message) noexcept {
  if (dst && size > 0) {
    const auto n = std::min(std::strlen(message), static_cast<size_t>(size - 1));
    std::memcpy(dst, message, n); dst[n] = 0;
  }
}
API int gd_abi_version() noexcept { return 2; }
// The audio worker restores its original floating-point mode on exit.
API unsigned int gd_begin_audio_thread() noexcept {
  const unsigned int previous = _mm_getcsr();
  _mm_setcsr(previous | 0x8040u); // FTZ + DAZ; x64 baseline SSE2
  return previous;
}
API void gd_end_audio_thread(unsigned int previous) noexcept { _mm_setcsr(previous); }
API Model* gd_open(const wchar_t* path, double sampleRate, int maxBlock, int isCab,
                   char* err, int errSize) noexcept {
  try {
    static std::once_flag activationSetup;
    std::call_once(activationSetup, [] {
      // Real NAM Core 0.6.2 API. A dense interpolated LUT avoids thousands of
      // scalar libm calls per block. Do not replace Tanh with the coarse fast_tanh.
      nam::activations::Activation::enable_lut("Tanh", -8.f, 8.f, 65537);
    });
    if (!path || maxBlock < 1 || maxBlock > 4096) throw std::runtime_error("Invalid arguments");
    nam::DspLoadOptions options; options.prewarm = false;
    auto dsp = nam::get_dsp(std::filesystem::path(path), options);
    if (!dsp || dsp->NumInputChannels() != 1 || dsp->NumOutputChannels() < 1 ||
        dsp->NumOutputChannels() > (isCab ? 2 : 1))
      throw std::runtime_error("MVP requires mono AMP and mono/stereo CAB");
    const double expected = dsp->GetExpectedSampleRate();
    if (sampleRate == 0) sampleRate = expected > 0 ? expected : 48000;
    if (!std::isfinite(sampleRate) || sampleRate < 8000 || sampleRate > 192000)
      throw std::runtime_error("Unsupported sample rate");
    if (expected > 0 && std::abs(expected - sampleRate) > .5 && !dsp->SupportsArbitrarySampleRate())
      throw std::runtime_error("NAM training sample rate differs from device. Match Windows input/output rate to the model.");
    dsp->SetPrewarmOnReset(true);
    dsp->Reset(sampleRate, maxBlock); // expensive work occurs before the stream starts
    return new Model{std::move(dsp), maxBlock};
  } catch (const std::exception& e) { error(err, errSize, e.what()); }
    catch (...) { error(err, errSize, "Unknown NAM load error"); }
  return nullptr;
}
API void gd_close(Model* model) noexcept { delete model; }
API double gd_expected_rate(Model* model) noexcept { return model ? model->dsp->GetExpectedSampleRate() : -1; }
API int gd_output_channels(Model* model) noexcept { return model ? model->dsp->NumOutputChannels() : 0; }
API int gd_process(Model* model, float* input, float* left, float* right, int frames) noexcept {
  if (!model || !input || !left || !right || frames < 0 || frames > model->maxBlock) return -1;
  try {
    float* ins[] = {input}; float* outs[] = {left, right};
    model->dsp->process(ins, outs, frames);
    if (model->dsp->NumOutputChannels() == 1) std::copy_n(left, frames, right);
    return 0;
  } catch (...) {
    std::fill_n(left, frames, 0.f); std::fill_n(right, frames, 0.f); return -2;
  }
}
