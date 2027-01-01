namespace WorldboxAccessories
{
    /// <summary>替换 Tooltip 属性区。无限耐久为 -1；人物页库存为 -1，仓库页佩戴数为 -1。</summary>
    public delegate void AccessoryTooltipAction(Tooltip tooltip, AccessoryAsset asset, int durability, int wornCount, int storedCount);

    public delegate bool AccessoryWearCheck(Actor pActor, AccessoryAsset pAsset);

    public delegate bool AccessoryCraftCheck(Actor pActor, AccessoryAsset pAsset);

    public delegate bool AccessoryBeforeDeathAction(BaseSimObject pSelf, WorldTile pTile);

    public delegate bool AccessoryDeathAction(BaseSimObject pSelf, WorldTile pTile);

    /// <summary>原版减伤前修改本次伤害；返回 false 取消伤害并短路后续饰品。</summary>
    public delegate bool AccessoryHitAction(BaseSimObject pSelf, BaseSimObject pAttacker, ref float pDamage, WorldTile pTile);

    public delegate bool AccessoryAttackAction(BaseSimObject pSelf, BaseSimObject pTarget, WorldTile pTile);

    public delegate bool AccessoryHealAction(BaseSimObject pSelf, ref float pHealAmount, WorldTile pTile);

    public delegate bool AccessorySpecialEffectAction(BaseSimObject pSelf, WorldTile pTile);

    public delegate bool AccessoryLevelUpAction(Actor pActor, int pNewLevel);

    public delegate bool AccessoryKillAction(BaseSimObject pSelf, BaseSimObject pVictim, WorldTile pTile);

    public delegate void AccessoryEquipAction(Accessory pAccessory, Actor pActor);

    public delegate void AccessoryDurabilityZeroAction(Accessory pAccessory, Actor pActor);
}
