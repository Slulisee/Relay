#pragma once
#include <cstddef>
#include <cstdint>
#include <cmath>

namespace relay::neural {
// Data-only custom profile. No embedded paths, media, code, speakers or operator graphs.
// All v1 fields have 32-bit little-endian storage. Check sum covers every preceding byte.
struct Profile {
    std::uint32_t magic{0x31545652u}, version{1},sourceSamples{},targetSamples{},pairs{};
    float fitError{},baselineError{};
    float projection[30][49]{};
    std::uint32_t checksum{};
    std::uint32_t digest() const noexcept {
        const auto* raw=reinterpret_cast<const unsigned char*>(this);
        std::uint32_t value=2166136261u;
        for(std::size_t i=0;i<offsetof(Profile,checksum);++i)value=(value^raw[i])*16777619u;
        return value;
    }
    bool valid() const noexcept {
        if(magic!=0x31545652u||version!=1||sourceSamples<144000||targetSamples<144000||
            sourceSamples>5760000||targetSamples>5760000||pairs<20||pairs>12000||
            !std::isfinite(fitError)||fitError<0||fitError>64||
            !std::isfinite(baselineError)||baselineError<0||baselineError>64)return false;
        for(const auto& row:projection) for(float w:row)
            if(!std::isfinite(w)||std::abs(w)>64.f)return false;
        return checksum==digest();
    }
};
static_assert(sizeof(Profile)==5912);
}
