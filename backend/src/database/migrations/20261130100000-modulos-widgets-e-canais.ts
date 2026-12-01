import { DataTypes, QueryInterface } from "sequelize";

const timestamps = {
  createdAt: { type: DataTypes.DATE, allowNull: false },
  updatedAt: { type: DataTypes.DATE, allowNull: false }
};

const empresa = {
  type: DataTypes.INTEGER,
  allowNull: false,
  references: { model: "Companies", key: "id" },
  onUpdate: "CASCADE",
  onDelete: "CASCADE"
};

module.exports = {
  up: async (queryInterface: QueryInterface) => {
    await queryInterface.createTable("CompanyModules", {
      id: { type: DataTypes.INTEGER, autoIncrement: true, primaryKey: true, allowNull: false },
      companyId: empresa,
      moduleKey: { type: DataTypes.STRING(64), allowNull: false },
      enabled: { type: DataTypes.BOOLEAN, allowNull: false, defaultValue: true },
      config: { type: DataTypes.TEXT, allowNull: true },
      ...timestamps
    });
    await queryInterface.addIndex("CompanyModules", ["companyId", "moduleKey"], {
      unique: true,
      name: "company_modules_company_module"
    });

    await queryInterface.createTable("Layouts", {
      id: { type: DataTypes.INTEGER, autoIncrement: true, primaryKey: true, allowNull: false },
      companyId: empresa,
      slot: { type: DataTypes.STRING(64), allowNull: false },
      scope: { type: DataTypes.STRING(16), allowNull: false },
      roleId: {
        type: DataTypes.INTEGER,
        allowNull: true,
        references: { model: "Roles", key: "id" },
        onUpdate: "CASCADE",
        onDelete: "CASCADE"
      },
      userId: {
        type: DataTypes.INTEGER,
        allowNull: true,
        references: { model: "Users", key: "id" },
        onUpdate: "CASCADE",
        onDelete: "CASCADE"
      },
      items: { type: DataTypes.TEXT, allowNull: false },
      locked: { type: DataTypes.BOOLEAN, allowNull: false, defaultValue: false },
      ...timestamps
    });
    await queryInterface.addIndex("Layouts", ["companyId", "slot"], { name: "layouts_company_slot" });

    await queryInterface.addColumn("Companies", "segment", {
      type: DataTypes.STRING(32),
      allowNull: true
    });

    await queryInterface.createTable("Vehicles", {
      id: { type: DataTypes.INTEGER, autoIncrement: true, primaryKey: true, allowNull: false },
      companyId: empresa,
      brand: { type: DataTypes.STRING(60), allowNull: false },
      model: { type: DataTypes.STRING(80), allowNull: false },
      version: { type: DataTypes.STRING(120), allowNull: true },
      modelYear: { type: DataTypes.INTEGER, allowNull: true },
      manufactureYear: { type: DataTypes.INTEGER, allowNull: true },
      plate: { type: DataTypes.STRING(10), allowNull: true },
      color: { type: DataTypes.STRING(40), allowNull: true },
      mileage: { type: DataTypes.INTEGER, allowNull: true },
      fuel: { type: DataTypes.STRING(20), allowNull: true },
      transmission: { type: DataTypes.STRING(20), allowNull: true },
      price: { type: DataTypes.DECIMAL(15, 2), allowNull: false, defaultValue: 0 },
      status: { type: DataTypes.STRING(16), allowNull: false, defaultValue: "disponivel" },
      notes: { type: DataTypes.TEXT, allowNull: true },
      photoUrl: { type: DataTypes.STRING(255), allowNull: true },
      ...timestamps
    });
    await queryInterface.addIndex("Vehicles", ["companyId", "status"], { name: "vehicles_company_status" });

    await queryInterface.createTable("VehicleInterests", {
      id: { type: DataTypes.INTEGER, autoIncrement: true, primaryKey: true, allowNull: false },
      companyId: empresa,
      vehicleId: {
        type: DataTypes.INTEGER,
        allowNull: false,
        references: { model: "Vehicles", key: "id" },
        onUpdate: "CASCADE",
        onDelete: "CASCADE"
      },
      contactId: {
        type: DataTypes.INTEGER,
        allowNull: false,
        references: { model: "Contacts", key: "id" },
        onUpdate: "CASCADE",
        onDelete: "CASCADE"
      },
      ticketId: {
        type: DataTypes.INTEGER,
        allowNull: true,
        references: { model: "Tickets", key: "id" },
        onUpdate: "CASCADE",
        onDelete: "SET NULL"
      },
      ...timestamps
    });
    await queryInterface.addIndex("VehicleInterests", ["vehicleId", "contactId"], {
      unique: true,
      name: "vehicle_interests_vehicle_contact"
    });

    await queryInterface.addColumn("Whatsapps", "channelType", {
      type: DataTypes.STRING(16),
      allowNull: false,
      defaultValue: "unmess"
    });
    await queryInterface.addColumn("Whatsapps", "externalId", {
      type: DataTypes.STRING(64),
      allowNull: true
    });
    await queryInterface.addColumn("Whatsapps", "businessAccountId", {
      type: DataTypes.STRING(64),
      allowNull: true
    });
  },

  down: async (queryInterface: QueryInterface) => {
    await queryInterface.removeColumn("Whatsapps", "businessAccountId");
    await queryInterface.removeColumn("Whatsapps", "externalId");
    await queryInterface.removeColumn("Whatsapps", "channelType");
    await queryInterface.dropTable("VehicleInterests");
    await queryInterface.dropTable("Vehicles");
    await queryInterface.removeColumn("Companies", "segment");
    await queryInterface.dropTable("Layouts");
    await queryInterface.dropTable("CompanyModules");
  }
};
