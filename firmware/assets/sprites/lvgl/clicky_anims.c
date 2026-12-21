#include "clicky_sprites.h"

static const lv_image_dsc_t * const idle_frames[] = { &clicky_idle_0, &clicky_idle_0, &clicky_idle_1, &clicky_idle_2, &clicky_idle_1, &clicky_idle_0, &clicky_idle_3, &clicky_idle_0 };
static const uint16_t idle_ms[] = { 170, 170, 170, 170, 170, 170, 170, 170 };
const clicky_anim_t clicky_anim_idle = { idle_frames, idle_ms, 8, true };

static const lv_image_dsc_t * const think_frames[] = { &clicky_think_0, &clicky_think_1, &clicky_think_2, &clicky_think_3, &clicky_think_4, &clicky_think_4 };
static const uint16_t think_ms[] = { 260, 260, 260, 260, 260, 260 };
const clicky_anim_t clicky_anim_think = { think_frames, think_ms, 6, true };

static const lv_image_dsc_t * const alert_frames[] = { &clicky_alert_0, &clicky_alert_1, &clicky_alert_2, &clicky_alert_3, &clicky_alert_4, &clicky_alert_5, &clicky_alert_6, &clicky_alert_6, &clicky_alert_0, &clicky_alert_0 };
static const uint16_t alert_ms[] = { 90, 90, 90, 90, 90, 90, 90, 90, 90, 90 };
const clicky_anim_t clicky_anim_alert = { alert_frames, alert_ms, 10, true };

static const lv_image_dsc_t * const celebrate_frames[] = { &clicky_celebrate_0, &clicky_celebrate_1, &clicky_celebrate_2, &clicky_celebrate_3, &clicky_celebrate_4, &clicky_celebrate_5, &clicky_celebrate_6, &clicky_celebrate_7, &clicky_celebrate_8, &clicky_celebrate_9, &clicky_celebrate_10, &clicky_celebrate_11 };
static const uint16_t celebrate_ms[] = { 85, 85, 85, 85, 85, 85, 85, 85, 85, 85, 85, 85 };
const clicky_anim_t clicky_anim_celebrate = { celebrate_frames, celebrate_ms, 12, false };

static const lv_image_dsc_t * const press_frames[] = { &clicky_idle_0, &clicky_press_0, &clicky_press_1, &clicky_press_1, &clicky_press_2, &clicky_press_3, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0, &clicky_idle_0 };
static const uint16_t press_ms[] = { 55, 55, 55, 55, 55, 55, 55, 55, 55, 55, 55, 55, 55, 55 };
const clicky_anim_t clicky_anim_press = { press_frames, press_ms, 14, false };

static const lv_image_dsc_t * const sleep_frames[] = { &clicky_sleep_0, &clicky_sleep_1, &clicky_sleep_2, &clicky_sleep_3 };
static const uint16_t sleep_ms[] = { 480, 480, 480, 480 };
const clicky_anim_t clicky_anim_sleep = { sleep_frames, sleep_ms, 4, true };

static const lv_image_dsc_t * const mode_home_frames[] = { &clicky_mode_home_0, &clicky_mode_home_1, &clicky_mode_home_2, &clicky_mode_home_3, &clicky_mode_home_4, &clicky_mode_home_5, &clicky_mode_home_6, &clicky_mode_home_7 };
static const uint16_t mode_home_ms[] = { 170, 170, 170, 170, 170, 170, 170, 170 };
const clicky_anim_t clicky_anim_mode_home = { mode_home_frames, mode_home_ms, 8, true };

static const lv_image_dsc_t * const press_home_frames[] = { &clicky_mode_home_0, &clicky_press_home_0, &clicky_press_home_1, &clicky_press_home_1, &clicky_press_home_0, &clicky_press_home_2, &clicky_mode_home_0 };
static const uint16_t press_home_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_home = { press_home_frames, press_home_ms, 7, false };

static const lv_image_dsc_t * const mode_deep_frames[] = { &clicky_mode_deep_0, &clicky_mode_deep_1, &clicky_mode_deep_2, &clicky_mode_deep_1, &clicky_mode_deep_0, &clicky_mode_deep_3 };
static const uint16_t mode_deep_ms[] = { 130, 130, 130, 130, 130, 130 };
const clicky_anim_t clicky_anim_mode_deep = { mode_deep_frames, mode_deep_ms, 6, true };

static const lv_image_dsc_t * const press_deep_frames[] = { &clicky_mode_deep_0, &clicky_press_deep_0, &clicky_press_deep_1, &clicky_press_deep_1, &clicky_press_deep_0, &clicky_press_deep_2, &clicky_mode_deep_0 };
static const uint16_t press_deep_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_deep = { press_deep_frames, press_deep_ms, 7, false };

static const lv_image_dsc_t * const mode_break_frames[] = { &clicky_mode_break_0, &clicky_mode_break_1, &clicky_mode_break_2, &clicky_mode_break_3, &clicky_mode_break_4, &clicky_mode_break_5, &clicky_mode_break_6, &clicky_mode_break_7 };
static const uint16_t mode_break_ms[] = { 170, 170, 170, 170, 170, 170, 170, 170 };
const clicky_anim_t clicky_anim_mode_break = { mode_break_frames, mode_break_ms, 8, true };

static const lv_image_dsc_t * const press_break_frames[] = { &clicky_mode_break_0, &clicky_press_break_0, &clicky_press_break_1, &clicky_press_break_1, &clicky_press_break_0, &clicky_press_break_2, &clicky_mode_break_0 };
static const uint16_t press_break_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_break = { press_break_frames, press_break_ms, 7, false };

static const lv_image_dsc_t * const mode_ready_frames[] = { &clicky_mode_ready_0, &clicky_mode_ready_1, &clicky_mode_ready_2, &clicky_mode_ready_3, &clicky_mode_ready_4, &clicky_mode_ready_0, &clicky_mode_ready_5, &clicky_mode_ready_0 };
static const uint16_t mode_ready_ms[] = { 170, 170, 170, 170, 170, 170, 170, 170 };
const clicky_anim_t clicky_anim_mode_ready = { mode_ready_frames, mode_ready_ms, 8, true };

static const lv_image_dsc_t * const press_ready_frames[] = { &clicky_mode_ready_0, &clicky_press_ready_0, &clicky_press_ready_1, &clicky_press_ready_1, &clicky_press_ready_0, &clicky_press_ready_2, &clicky_mode_ready_0 };
static const uint16_t press_ready_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_ready = { press_ready_frames, press_ready_ms, 7, false };

static const lv_image_dsc_t * const mode_dev_frames[] = { &clicky_mode_dev_0, &clicky_mode_dev_1, &clicky_mode_dev_2, &clicky_mode_dev_3, &clicky_mode_dev_0, &clicky_mode_dev_1, &clicky_mode_dev_2, &clicky_mode_dev_3 };
static const uint16_t mode_dev_ms[] = { 220, 220, 220, 220, 220, 220, 220, 220 };
const clicky_anim_t clicky_anim_mode_dev = { mode_dev_frames, mode_dev_ms, 8, true };

static const lv_image_dsc_t * const press_dev_frames[] = { &clicky_mode_dev_0, &clicky_press_dev_0, &clicky_press_dev_1, &clicky_press_dev_1, &clicky_press_dev_0, &clicky_press_dev_2, &clicky_mode_dev_0 };
static const uint16_t press_dev_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_dev = { press_dev_frames, press_dev_ms, 7, false };

static const lv_image_dsc_t * const mode_discord_frames[] = { &clicky_mode_discord_0, &clicky_mode_discord_1, &clicky_mode_discord_2, &clicky_mode_discord_3, &clicky_mode_discord_4, &clicky_mode_discord_5, &clicky_mode_discord_6, &clicky_mode_discord_7 };
static const uint16_t mode_discord_ms[] = { 110, 110, 110, 110, 110, 110, 110, 110 };
const clicky_anim_t clicky_anim_mode_discord = { mode_discord_frames, mode_discord_ms, 8, true };

static const lv_image_dsc_t * const press_discord_frames[] = { &clicky_mode_discord_0, &clicky_press_discord_0, &clicky_press_discord_1, &clicky_press_discord_1, &clicky_press_discord_0, &clicky_press_discord_2, &clicky_mode_discord_0 };
static const uint16_t press_discord_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_discord = { press_discord_frames, press_discord_ms, 7, false };

static const lv_image_dsc_t * const mode_mute_frames[] = { &clicky_mode_mute_0, &clicky_mode_mute_1, &clicky_mode_mute_2, &clicky_mode_mute_3, &clicky_mode_mute_4, &clicky_mode_mute_1, &clicky_mode_mute_2, &clicky_mode_mute_3 };
static const uint16_t mode_mute_ms[] = { 110, 110, 110, 110, 110, 110, 110, 110 };
const clicky_anim_t clicky_anim_mode_mute = { mode_mute_frames, mode_mute_ms, 8, true };

static const lv_image_dsc_t * const press_mute_frames[] = { &clicky_mode_mute_0, &clicky_press_mute_0, &clicky_press_mute_1, &clicky_press_mute_1, &clicky_press_mute_0, &clicky_press_mute_2, &clicky_mode_mute_0 };
static const uint16_t press_mute_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_mute = { press_mute_frames, press_mute_ms, 7, false };

static const lv_image_dsc_t * const mode_deaf_frames[] = { &clicky_mode_deaf_0, &clicky_mode_deaf_0, &clicky_mode_deaf_1, &clicky_mode_deaf_1, &clicky_mode_deaf_1, &clicky_mode_deaf_0, &clicky_mode_deaf_2, &clicky_mode_deaf_0 };
static const uint16_t mode_deaf_ms[] = { 200, 200, 200, 200, 200, 200, 200, 200 };
const clicky_anim_t clicky_anim_mode_deaf = { mode_deaf_frames, mode_deaf_ms, 8, true };

static const lv_image_dsc_t * const press_deaf_frames[] = { &clicky_mode_deaf_0, &clicky_press_deaf_0, &clicky_press_deaf_1, &clicky_press_deaf_1, &clicky_press_deaf_0, &clicky_press_deaf_2, &clicky_mode_deaf_0 };
static const uint16_t press_deaf_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_deaf = { press_deaf_frames, press_deaf_ms, 7, false };

static const lv_image_dsc_t * const mode_game_frames[] = { &clicky_mode_game_0, &clicky_mode_game_1, &clicky_mode_game_2, &clicky_mode_game_3, &clicky_mode_game_4, &clicky_mode_game_5, &clicky_mode_game_6, &clicky_mode_game_3 };
static const uint16_t mode_game_ms[] = { 120, 120, 120, 120, 120, 120, 120, 120 };
const clicky_anim_t clicky_anim_mode_game = { mode_game_frames, mode_game_ms, 8, true };

static const lv_image_dsc_t * const press_game_frames[] = { &clicky_press_game_0, &clicky_press_game_1, &clicky_press_game_2, &clicky_press_game_2, &clicky_press_game_1, &clicky_press_game_3, &clicky_press_game_0 };
static const uint16_t press_game_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_game = { press_game_frames, press_game_ms, 7, false };

static const lv_image_dsc_t * const mode_music_frames[] = { &clicky_mode_music_0, &clicky_mode_music_1, &clicky_mode_music_2, &clicky_mode_music_3, &clicky_mode_music_4, &clicky_mode_music_5, &clicky_mode_music_6, &clicky_mode_music_7 };
static const uint16_t mode_music_ms[] = { 170, 170, 170, 170, 170, 170, 170, 170 };
const clicky_anim_t clicky_anim_mode_music = { mode_music_frames, mode_music_ms, 8, true };

static const lv_image_dsc_t * const press_music_frames[] = { &clicky_mode_music_0, &clicky_press_music_0, &clicky_press_music_1, &clicky_press_music_1, &clicky_press_music_0, &clicky_press_music_2, &clicky_mode_music_0 };
static const uint16_t press_music_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_music = { press_music_frames, press_music_ms, 7, false };

static const lv_image_dsc_t * const mode_chill_frames[] = { &clicky_mode_chill_0, &clicky_mode_chill_0, &clicky_mode_chill_1, &clicky_mode_chill_1, &clicky_mode_chill_1, &clicky_mode_chill_0, &clicky_mode_chill_2, &clicky_mode_chill_0 };
static const uint16_t mode_chill_ms[] = { 200, 200, 200, 200, 200, 200, 200, 200 };
const clicky_anim_t clicky_anim_mode_chill = { mode_chill_frames, mode_chill_ms, 8, true };

static const lv_image_dsc_t * const press_chill_frames[] = { &clicky_mode_chill_0, &clicky_press_chill_0, &clicky_press_chill_1, &clicky_press_chill_1, &clicky_press_chill_0, &clicky_press_chill_2, &clicky_mode_chill_0 };
static const uint16_t press_chill_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_chill = { press_chill_frames, press_chill_ms, 7, false };

static const lv_image_dsc_t * const mode_pc_frames[] = { &clicky_mode_pc_0, &clicky_mode_pc_1, &clicky_mode_pc_2, &clicky_mode_pc_1, &clicky_mode_pc_3, &clicky_mode_pc_4, &clicky_mode_pc_5, &clicky_mode_pc_4 };
static const uint16_t mode_pc_ms[] = { 85, 85, 85, 85, 85, 85, 85, 85 };
const clicky_anim_t clicky_anim_mode_pc = { mode_pc_frames, mode_pc_ms, 8, true };

static const lv_image_dsc_t * const press_pc_frames[] = { &clicky_mode_pc_0, &clicky_press_pc_0, &clicky_press_pc_1, &clicky_press_pc_1, &clicky_press_pc_0, &clicky_press_pc_2, &clicky_mode_pc_0 };
static const uint16_t press_pc_ms[] = { 55, 55, 55, 55, 55, 55, 440 };
const clicky_anim_t clicky_anim_press_pc = { press_pc_frames, press_pc_ms, 7, false };
