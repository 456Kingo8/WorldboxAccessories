namespace WorldboxAccessories
{
    public delegate bool AccessoryWearCheck(Actor pActor, AccessoryAsset pAsset);

    public delegate bool AccessoryCraftCheck(Actor pActor, AccessoryAsset pAsset);

    public delegate bool AccessoryBeforeDeathAction(BaseSimObject pSelf, WorldTile pTile);

    public delegate bool AccessoryDeathAction(BaseSimObject pSelf, WorldTile pTile);

    public delegate bool AccessoryHitAction(BaseSimObject pSelf, BaseSimObject pAttacker, WorldTile pTile);

    public delegate bool AccessoryAttackAction(BaseSimObject pSelf, BaseSimObject pTarget, WorldTile pTile);

    public delegate bool AccessoryHealAction(BaseSimObject pSelf, ref float pHealAmount, WorldTile pTile);

    public delegate bool AccessorySpecialEffectAction(BaseSimObject pSelf, WorldTile pTile);

    public delegate bool AccessoryLevelUpAction(Actor pActor, int pNewLevel);

    public delegate bool AccessoryKillAction(BaseSimObject pSelf, BaseSimObject pVictim, WorldTile pTile);

    public delegate void AccessoryEquipAction(Accessory pAccessory, Actor pActor);

    public delegate void AccessoryDurabilityZeroAction(Accessory pAccessory, Actor pActor);
}
