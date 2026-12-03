#pragma once

struct CampaignTestLoadout {
    bool invulnerability = true;
    bool max_weapons = true;
    bool unlimited_ammo = true;
};

bool MechAssaultConsumeCampaignTestRequest(CampaignTestLoadout& loadout);
void MechAssaultReportCampaignTestLoadout(const CampaignTestLoadout& loadout);
