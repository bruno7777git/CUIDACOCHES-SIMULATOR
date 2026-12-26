using System.Collections.Generic;

namespace Cuidacoches.Gameplay.Jobs
{
    public static class StreetJobCatalog
    {
        public static IReadOnlyList<StreetJobDefinition> CreateDefaultCatalog()
        {
            return new List<StreetJobDefinition>
            {
                // El Negro — fierros, bardo y reducciones
                new StreetJobDefinition(
                    jobId: "job_negro_loot_1",
                    contactId: ContactTrustState.ContactElNegro,
                    objectiveType: StreetJobObjectiveType.LootCars,
                    targetCount: 1,
                    rewardCash: 45,
                    rewardXp: 20,
                    rewardTrust: 10,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_negro_loot_1"),
                new StreetJobDefinition(
                    jobId: "job_negro_scratch_2",
                    contactId: ContactTrustState.ContactElNegro,
                    objectiveType: StreetJobObjectiveType.ScratchCars,
                    targetCount: 2,
                    rewardCash: 40,
                    rewardXp: 15,
                    rewardTrust: 10,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_negro_scratch_2"),
                new StreetJobDefinition(
                    jobId: "job_negro_clamp_1",
                    contactId: ContactTrustState.ContactElNegro,
                    objectiveType: StreetJobObjectiveType.RemoveClamp,
                    targetCount: 1,
                    rewardCash: 65,
                    rewardXp: 25,
                    rewardTrust: 14,
                    expiresAfterBlocks: 2,
                    minTrust: 30,
                    messageKey: "sms_job_negro_clamp_1"),
                new StreetJobDefinition(
                    jobId: "job_negro_sell_2",
                    contactId: ContactTrustState.ContactElNegro,
                    objectiveType: StreetJobObjectiveType.SellItems,
                    targetCount: 2,
                    rewardCash: 85,
                    rewardXp: 30,
                    rewardTrust: 15,
                    expiresAfterBlocks: 3,
                    minTrust: 60,
                    messageKey: "sms_job_negro_sell_2"),

                // La Beba — laburo rapido y doble fila
                new StreetJobDefinition(
                    jobId: "job_beba_park_2",
                    contactId: ContactTrustState.ContactLaBeba,
                    objectiveType: StreetJobObjectiveType.ParkCars,
                    targetCount: 2,
                    rewardCash: 35,
                    rewardXp: 15,
                    rewardTrust: 10,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_beba_park_2"),
                new StreetJobDefinition(
                    jobId: "job_beba_windshield_2",
                    contactId: ContactTrustState.ContactLaBeba,
                    objectiveType: StreetJobObjectiveType.CleanWindshields,
                    targetCount: 2,
                    rewardCash: 30,
                    rewardXp: 12,
                    rewardTrust: 8,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_beba_windshield_2"),
                new StreetJobDefinition(
                    jobId: "job_beba_doublepark_1",
                    contactId: ContactTrustState.ContactLaBeba,
                    objectiveType: StreetJobObjectiveType.ParkCars,
                    targetCount: 1,
                    rewardCash: 55,
                    rewardXp: 22,
                    rewardTrust: 12,
                    expiresAfterBlocks: 2,
                    minTrust: 30,
                    messageKey: "sms_job_beba_doublepark_1",
                    requireIllegalZone: true),
                new StreetJobDefinition(
                    jobId: "job_beba_sell_3",
                    contactId: ContactTrustState.ContactLaBeba,
                    objectiveType: StreetJobObjectiveType.SellItems,
                    targetCount: 3,
                    rewardCash: 75,
                    rewardXp: 25,
                    rewardTrust: 14,
                    expiresAfterBlocks: 3,
                    minTrust: 60,
                    messageKey: "sms_job_beba_sell_3"),

                // El Cabo Sosa — arreglos, cobertura y calle tranquila
                new StreetJobDefinition(
                    jobId: "job_sosa_park_clean_3",
                    contactId: ContactTrustState.ContactCaboSosa,
                    objectiveType: StreetJobObjectiveType.ParkCars,
                    targetCount: 3,
                    rewardCash: 40,
                    rewardXp: 15,
                    rewardTrust: 10,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_sosa_park_clean_3"),
                new StreetJobDefinition(
                    jobId: "job_sosa_bribe_1",
                    contactId: ContactTrustState.ContactCaboSosa,
                    objectiveType: StreetJobObjectiveType.ResolveBribe,
                    targetCount: 1,
                    rewardCash: 50,
                    rewardXp: 20,
                    rewardTrust: 15,
                    expiresAfterBlocks: 2,
                    minTrust: 0,
                    messageKey: "sms_job_sosa_bribe_1",
                    requireAcceptedBribe: true),
                new StreetJobDefinition(
                    jobId: "job_sosa_clamp_clean_1",
                    contactId: ContactTrustState.ContactCaboSosa,
                    objectiveType: StreetJobObjectiveType.RemoveClamp,
                    targetCount: 1,
                    rewardCash: 70,
                    rewardXp: 25,
                    rewardTrust: 14,
                    expiresAfterBlocks: 2,
                    minTrust: 30,
                    messageKey: "sms_job_sosa_clamp_clean_1"),
                new StreetJobDefinition(
                    jobId: "job_sosa_bribe_2",
                    contactId: ContactTrustState.ContactCaboSosa,
                    objectiveType: StreetJobObjectiveType.ResolveBribe,
                    targetCount: 2,
                    rewardCash: 110,
                    rewardXp: 35,
                    rewardTrust: 16,
                    expiresAfterBlocks: 3,
                    minTrust: 60,
                    messageKey: "sms_job_sosa_bribe_2",
                    requireAcceptedBribe: true)
            };
        }
    }
}
