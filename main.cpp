#include <switch.h>
#include <SDL2/SDL.h>
#include <SDL2/SDL_ttf.h>
#include <SDL2/SDL_image.h>
#include <dirent.h>
#include <sys/stat.h>
#include <unistd.h>
#include <zlib.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>
#include <fstream>
#include <sstream>

struct ModEntry {
    std::string folder, id, name, version, authors, description, assetsZip;
    bool enabled = false;
};

static std::string extractJsonString(const std::string& json, const std::string& key) {
    std::string pat = "\"" + key + "\"";
    size_t pos = json.find(pat);
    if (pos == std::string::npos) return "";
    pos = json.find(':', pos + pat.size());
    if (pos == std::string::npos) return "";
    size_t q1 = json.find('"', pos + 1);
    if (q1 == std::string::npos) return "";
    size_t q2 = q1 + 1;
    while (q2 < json.size()) {
        if (json[q2] == '"' && json[q2 - 1] != '\\') break;
        q2++;
    }
    return (q2 >= json.size()) ? "" : json.substr(q1 + 1, q2 - q1 - 1);
}

static std::string extractJsonArrayStrings(const std::string& json, const std::string& key) {
    std::string pat = "\"" + key + "\"";
    size_t pos = json.find(pat);
    if (pos == std::string::npos) return "";
    size_t b1 = json.find('[', pos), b2 = json.find(']', b1);
    if (b1 == std::string::npos || b2 == std::string::npos) return extractJsonString(json, key);
    std::string sub = json.substr(b1 + 1, b2 - b1 - 1), out;
    size_t p = 0;
    while ((p = sub.find('"', p)) != std::string::npos) {
        size_t e = sub.find('"', p + 1);
        if (e == std::string::npos) break;
        if (!out.empty()) out += ", ";
        out += sub.substr(p + 1, e - p - 1);
        p = e + 1;
    }
    return out;
}

static bool patchTextureInResS(FILE* fResS, const uint8_t* pngData, size_t pngSize, long offset, int targetW, int targetH) {
    SDL_RWops* rw = SDL_RWFromConstMem(pngData, (int)pngSize);
    if (!rw) return false;
    SDL_Surface* surf = IMG_Load_RW(rw, 1);
    if (!surf) return false;
    SDL_Surface* rgba = SDL_ConvertSurfaceFormat(surf, SDL_PIXELFORMAT_RGBA32, 0);
    SDL_FreeSurface(surf);
    if (!rgba) return false;
    if (rgba->w != targetW || rgba->h != targetH) {
        SDL_Surface* scaled = SDL_CreateRGBSurfaceWithFormat(0, targetW, targetH, 32, SDL_PIXELFORMAT_RGBA32);
        SDL_BlitScaled(rgba, NULL, scaled, NULL);
        SDL_FreeSurface(rgba);
        rgba = scaled;
    }
    std::vector<uint8_t> flipped(targetW * targetH * 4);
    int rowBytes = targetW * 4;
    for (int y = 0; y < targetH; y++)
        memcpy(&flipped[y * rowBytes], (uint8_t*)rgba->pixels + (targetH - 1 - y) * rgba->pitch, rowBytes);
    SDL_FreeSurface(rgba);
    fseek(fResS, offset, SEEK_SET);
    return fwrite(flipped.data(), 1, flipped.size(), fResS) == flipped.size();
}

static int applyZipMod(const std::string& zipPath, FILE* fResS) {
    FILE* f = fopen(zipPath.c_str(), "rb");
    if (!f) return 0;
    fseek(f, 0, SEEK_END); long fsize = ftell(f); fseek(f, 0, SEEK_SET);
    std::vector<uint8_t> buf(fsize);
    if (fread(buf.data(), 1, fsize, f) != (size_t)fsize) { fclose(f); return 0; }
    fclose(f);
    int patched = 0; size_t i = 0;
    while (i + 30 < buf.size()) {
        if (buf[i] == 0x50 && buf[i+1] == 0x4b && buf[i+2] == 0x03 && buf[i+3] == 0x04) {
            uint16_t method = buf[i+8] | (buf[i+9] << 8);
            uint32_t compSize = buf[i+18] | (buf[i+19] << 8) | (buf[i+20] << 16) | (buf[i+21] << 24);
            uint32_t uncompSize = buf[i+22] | (buf[i+23] << 8) | (buf[i+24] << 16) | (buf[i+25] << 24);
            uint16_t nameLen = buf[i+26] | (buf[i+27] << 8);
            uint16_t extraLen = buf[i+28] | (buf[i+29] << 8);
            size_t dataStart = i + 30 + nameLen + extraLen;
            if (dataStart + compSize > buf.size()) break;
            std::string fname((char*)&buf[i + 30], nameLen);
            std::vector<uint8_t> raw; bool ok = false;
            if (method == 0) { raw.assign(buf.begin() + dataStart, buf.begin() + dataStart + compSize); ok = true; }
            else if (method == 8) {
                raw.resize(uncompSize); z_stream strm{};
                strm.next_in = &buf[dataStart]; strm.avail_in = compSize;
                strm.next_out = raw.data(); strm.avail_out = uncompSize;
                if (inflateInit2(&strm, -MAX_WBITS) == Z_OK) {
                    if (inflate(&strm, Z_FINISH) == Z_STREAM_END) ok = true;
                    inflateEnd(&strm);
                }
            }
            if (ok && fname.find(".png") != std::string::npos) {
                long off = -1; int w = 0, h = 0;
                if (fname.find("topview_player_skin_picocat_03") != std::string::npos) { off = 25845504; w = 512; h = 512; }
                else if (fname.find("player_skin_picocat_03") != std::string::npos) { off = 109218496; w = 512; h = 512; }
                else if (fname.find("skinGroupImage_PicoCat_03") != std::string::npos) { off = 97005760; w = 64; h = 64; }
                else if (fname.find("skinGroupImage_SonicPicoCat_03") != std::string::npos) { off = 90516160; w = 64; h = 64; }
                if (off >= 0 && patchTextureInResS(fResS, raw.data(), raw.size(), off, w, h)) patched++;
            }
            i = dataStart + compSize;
        } else i++;
    }
    return patched;
}
static void ensureDirs(const std::string& path) {
    std::string cur;
    for (size_t i = 0; i < path.size(); i++) {
        cur += path[i];
        if (path[i] == '/' || i == path.size() - 1) mkdir(cur.c_str(), 0777);
    }
}

static bool copyFile(const std::string& src, const std::string& dst) {
    FILE* in = fopen(src.c_str(), "rb");
    if (!in) return false;
    FILE* out = fopen(dst.c_str(), "wb");
    if (!out) { fclose(in); return false; }
    std::vector<uint8_t> buf(1024 * 1024); size_t n;
    while ((n = fread(buf.data(), 1, buf.size(), in)) > 0) fwrite(buf.data(), 1, n, out);
    fclose(in); fclose(out); return true;
}

static void drawText(SDL_Renderer* ren, TTF_Font* font, const std::string& text, int x, int y, SDL_Color col) {
    if (text.empty()) return;
    SDL_Surface* s = TTF_RenderUTF8_Blended(font, text.c_str(), col);
    if (!s) return;
    SDL_Texture* t = SDL_CreateTextureFromSurface(ren, s);
    SDL_Rect dst{x, y, s->w, s->h};
    SDL_RenderCopy(ren, t, NULL, &dst);
    SDL_DestroyTexture(t); SDL_FreeSurface(s);
}

int main(int argc, char* argv[]) {
    plInitialize(PlServiceType_User);
    PlFontData fontData; plGetSharedFontByType(&fontData, PlSharedFontType_Standard);
    SDL_Init(SDL_INIT_VIDEO | SDL_INIT_JOYSTICK); TTF_Init(); IMG_Init(IMG_INIT_PNG | IMG_INIT_JPG);
    SDL_Window* win = SDL_CreateWindow("SppModManager", 0, 0, 1280, 720, SDL_WINDOW_SHOWN);
    SDL_Renderer* ren = SDL_CreateRenderer(win, -1, SDL_RENDERER_ACCELERATED | SDL_RENDERER_PRESENTVSYNC);
    TTF_Font* fontTitle = TTF_OpenFontRW(SDL_RWFromConstMem(fontData.address, fontData.size), 0, 28);
    TTF_Font* fontReg = TTF_OpenFontRW(SDL_RWFromConstMem(fontData.address, fontData.size), 0, 22);
    TTF_Font* fontSmall = TTF_OpenFontRW(SDL_RWFromConstMem(fontData.address, fontData.size), 0, 18);

    ensureDirs("sdmc:/mods/SonicPicoPark/_base");
    std::vector<ModEntry> mods;
    if (DIR* dir = opendir("sdmc:/mods/SonicPicoPark")) {
        struct dirent* ent;
        while ((ent = readdir(dir)) != NULL) {
            if (ent->d_name[0] == '.' || ent->d_name[0] == '_') continue;
            std::string mdir = std::string("sdmc:/mods/SonicPicoPark/") + ent->d_name;
            std::ifstream jf(mdir + "/mod.json");
            if (!jf.good()) continue;
            std::stringstream ss; ss << jf.rdbuf(); std::string js = ss.str();
            ModEntry m{mdir, extractJsonString(js, "id"), extractJsonString(js, "name"), extractJsonString(js, "version"), extractJsonArrayStrings(js, "authors"), extractJsonString(js, "description"), extractJsonString(js, "assets"), false};
            if (m.name.empty()) m.name = ent->d_name;
            if (m.version.empty()) m.version = "1.0.0";
            if (m.authors.empty()) m.authors = extractJsonString(js, "author");
            mods.push_back(m);
        }
        closedir(dir);
    }

    PadState pad; padConfigureInput(1, HidNpadStyleSet_NpadStandard); padInitializeDefault(&pad);
    int sel = 0; bool darkTheme = false, ruLang = true;
    std::string statusMsg = "Готово. Поместите моды в sdmc:/mods/SonicPicoPark/ и оригинал .resS в _base/";

    while (appletMainLoop()) {
        padUpdate(&pad); u64 kDown = padGetButtonsDown(&pad);
        if (kDown & HidNpadButton_B) break;
        if (!mods.empty()) {
            if (kDown & HidNpadButton_AnyDown) sel = (sel + 1) % (int)mods.size();
            if (kDown & HidNpadButton_AnyUp) sel = (sel - 1 + (int)mods.size()) % (int)mods.size();
            if (kDown & HidNpadButton_A) mods[sel].enabled = !mods[sel].enabled;
        }
        if (kDown & HidNpadButton_Y) darkTheme = !darkTheme;
        if (kDown & HidNpadButton_L || kDown & HidNpadButton_R) ruLang = !ruLang;
        if (kDown & HidNpadButton_X) {
            std::string targetDir = "sdmc:/atmosphere/contents/0100A1A029580000/romfs/Data";
            std::string targetResS = targetDir + "/resources.assets.resS";
            std::string baseResS = "sdmc:/mods/SonicPicoPark/_base/resources.assets.resS";
            bool anyEnabled = false; for (auto& m : mods) if (m.enabled) anyEnabled = true;
            if (!anyEnabled) { unlink(targetResS.c_str()); statusMsg = ruLang ? "Все моды отключены." : "All mods disabled."; }
            else {
                ensureDirs(targetDir);
                if (!copyFile(baseResS, targetResS)) statusMsg = ruLang ? "Ошибка: нет _base/resources.assets.resS!" : "Error: missing _base/resources.assets.resS!";
                else {
                    FILE* fResS = fopen(targetResS.c_str(), "r+b"); int total = 0;
                    if (fResS) { for (auto& m : mods) if (m.enabled && !m.assetsZip.empty()) total += applyZipMod(m.folder + "/" + m.assetsZip, fResS); fclose(fResS); }
                    statusMsg = (ruLang ? "Применено! Текстур: " : "Applied! Patched: ") + std::to_string(total);
                }
            }
        }
        if (kDown & HidNpadButton_Plus) appletRequestLaunchApplication(0x0100A1A029580000ULL, NULL);

        SDL_Color bg = darkTheme ? SDL_Color{28,30,36,255} : SDL_Color{245,246,250,255};
        SDL_Color card = darkTheme ? SDL_Color{38,41,49,255} : SDL_Color{255,255,255,255};
        SDL_Color border = darkTheme ? SDL_Color{65,70,82,255} : SDL_Color{215,220,228,255};
        SDL_Color fg = darkTheme ? SDL_Color{240,242,248,255} : SDL_Color{28,32,38,255};
        SDL_Color muted = darkTheme ? SDL_Color{160,168,180,255} : SDL_Color{105,115,130,255};
        SDL_Color accent{37,118,232,255}, rowSel = darkTheme ? SDL_Color{52,68,96,255} : SDL_Color{228,240,255,255};

        SDL_SetRenderDrawColor(ren, bg.r, bg.g, bg.b, 255); SDL_RenderClear(ren);
        drawText(ren, fontTitle, "Sonic Pico Park Mod Manager", 40, 28, fg);
        drawText(ren, fontSmall, "Switch LayeredFS Port (TitleID: 0100A1A029580000)", 42, 64, muted);

        SDL_Rect pT{940,30,140,40}, pL{1100,30,140,40}, tbl{40,100,1200,430}, bA{40,610,220,56}, bL{280,610,270,56};
        SDL_SetRenderDrawColor(ren, card.r, card.g, card.b, 255); SDL_RenderFillRect(ren, &pT); SDL_RenderFillRect(ren, &pL); SDL_RenderFillRect(ren, &tbl); SDL_RenderFillRect(ren, &bL);
        SDL_SetRenderDrawColor(ren, border.r, border.g, border.b, 255); SDL_RenderDrawRect(ren, &pT); SDL_RenderDrawRect(ren, &pL); SDL_RenderDrawRect(ren, &tbl); SDL_RenderDrawRect(ren, &bL);
        drawText(ren, fontSmall, darkTheme ? "[Y] Dark" : "[Y] Light", 965, 39, fg);
        drawText(ren, fontSmall, ruLang ? "[L/R] RU" : "[L/R] EN", 1128, 39, fg);

        drawText(ren, fontSmall, ruLang ? "Вкл" : "On", 65, 114, muted);
        drawText(ren, fontSmall, ruLang ? "Мод" : "Mod", 150, 114, muted);
        drawText(ren, fontSmall, ruLang ? "Версия" : "Version", 560, 114, muted);
        drawText(ren, fontSmall, ruLang ? "Авторы" : "Authors", 740, 114, muted);
        SDL_RenderDrawLine(ren, 40, 146, 1240, 146);

        if (mods.empty()) drawText(ren, fontReg, ruLang ? "Моды не найдены в sdmc:/mods/SonicPicoPark/" : "No mods found in sdmc:/mods/SonicPicoPark/", 380, 290, muted);
        else for (int i = 0; i < (int)mods.size() && i < 7; i++) {
            int ry = 152 + i * 52;
            if (i == sel) { SDL_Rect rH{42,ry,1196,48}; SDL_SetRenderDrawColor(ren, rowSel.r, rowSel.g, rowSel.b, 255); SDL_RenderFillRect(ren, &rH); }
            SDL_Rect cb{68,ry+11,26,26};
            if (mods[i].enabled) { SDL_SetRenderDrawColor(ren, accent.r, accent.g, accent.b, 255); SDL_RenderFillRect(ren, &cb); drawText(ren, fontSmall, "V", 74, ry+13, {255,255,255,255}); }
            else { SDL_SetRenderDrawColor(ren, border.r, border.g, border.b, 255); SDL_RenderDrawRect(ren, &cb); }
            drawText(ren, fontReg, mods[i].name, 150, ry+11, fg); drawText(ren, fontReg, mods[i].version, 560, ry+11, fg); drawText(ren, fontReg, mods[i].authors, 740, ry+11, muted);
        }
        drawText(ren, fontSmall, statusMsg, 42, 550, fg);
        SDL_SetRenderDrawColor(ren, accent.r, accent.g, accent.b, 255); SDL_RenderFillRect(ren, &bA);
        drawText(ren, fontReg, ruLang ? "[X] Применить" : "[X] Apply", 72, 625, {255,255,255,255});
        drawText(ren, fontReg, ruLang ? "[+] Запустить игру" : "[+] Launch game", 308, 625, fg);
        drawText(ren, fontSmall, ruLang ? "[A] Выбрать   [B] Выход" : "[A] Toggle   [B] Exit", 1010, 628, muted);
        SDL_RenderPresent(ren);
    }
    IMG_Quit(); TTF_Quit(); SDL_Quit(); plExit(); return 0;
}
