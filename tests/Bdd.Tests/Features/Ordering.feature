Feature: 商品訂購流程
  As a buyer
  I want to place an order that flows through payment and inventory
  So that the order ends up Completed and stock is decremented

Scenario: 成功訂購並扣庫存
  Given 商品 "iPhone 16" 庫存為 100 單價 100 元
  When 使用者下單購買 1 件 "iPhone 16"
  Then 庫存應減少為 99
  And 訂單狀態應為 "Completed"
  And 支付狀態應為 "Succeeded"

Scenario: 庫存不足造成訂單卡在 Created
  Given 商品 "Game Console" 庫存為 1 單價 50 元
  When 使用者下單購買 5 件 "Game Console"
  Then 庫存應減少為 1
  And 訂單狀態應為 "Created"
