#pragma once
#include <cstdio>

namespace local {
    // Declining a format allows the Windows provider to try it. A known
    // incomplete stream must not be rescued by a decoder that ignores EOF.
    enum Result { Decoded, Unsupported, Incomplete, Limit, WriteFailure, ReadFailure, PreferExternal };
    Result decode(const wchar_t* path, FILE* out);
    int preview(const wchar_t* rate);
}
