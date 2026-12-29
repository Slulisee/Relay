#pragma once
#include <memory>
#include <string>
#include <vector>
namespace relay {
class Mixer;
class Standalone {
    struct Impl;
    std::unique_ptr<Impl> impl;
public:
    explicit Standalone(Mixer&);
    ~Standalone();
    std::string command(const std::vector<std::string>&);
    std::string attach();
    std::string detach();
    std::string note();
    std::string inputId()const;
    bool healthy();
};
}
