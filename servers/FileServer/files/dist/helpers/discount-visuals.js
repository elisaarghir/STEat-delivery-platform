(() => {
  const staffId = "b1f2c3d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d";
  const discount = Object.freeze({ amount: 20 });
  let discountRestaurantIdPromise = null;

  function parsePrice(value) {
    if (typeof value === "number") return Number.isFinite(value) ? value : 0;
    const match = String(value ?? "").replace(",", ".").match(/-?\d+(?:\.\d+)?/);
    return match ? Number(match[0]) : 0;
  }

  function roundPrice(value) {
    return Math.round((value + Number.EPSILON) * 100) / 100;
  }

  function formatPrice(value) {
    const amount = parsePrice(value);
    return `${Number.isInteger(amount) ? amount : amount.toFixed(2)} €`;
  }

  function discountedPrice(value) {
    return roundPrice(parsePrice(value) * (1 - discount.amount / 100));
  }

  function getDiscountRestaurantId() {
    if (!discountRestaurantIdPromise) {
      discountRestaurantIdPromise = fetch(`${API_URL}/api/user/${encodeURIComponent(staffId)}/get`)
        .then((response) => {
          if (!response.ok) throw new Error("Failed to fetch discount restaurant");
          return response.json();
        })
        .then((user) => user?.restaurantInfos?.id ?? null)
        .catch((error) => {
          console.error(error);
          return null;
        });
    }
    return discountRestaurantIdPromise;
  }

  function isDiscountedRestaurant(restaurantId) {
    if (restaurantId == null) return Promise.resolve(false);
    return getDiscountRestaurantId().then((discountedId) =>
      discountedId != null && String(discountedId) === String(restaurantId),
    );
  }

  function createRegularPriceDisplay(value) {
    const display = document.createElement("span");
    display.className = "regular-price";
    display.textContent = formatPrice(value);
    display.setAttribute("aria-label", `Price ${formatPrice(value)}.`);
    return display;
  }

  function renderDiscountedPrice(display, originalAmount, saleAmount) {
    display.className = "discount-price";
    display.setAttribute(
      "aria-label",
      `${discount.amount}% off. Original price ${formatPrice(originalAmount)}. Discounted price ${formatPrice(saleAmount)}.`,
    );

    const original = document.createElement("s");
    original.className = "discount-price__original";
    original.setAttribute("aria-hidden", "true");
    original.textContent = formatPrice(originalAmount);

    const current = document.createElement("strong");
    current.className = "discount-price__current";
    current.textContent = formatPrice(saleAmount);

    const badge = document.createElement("span");
    badge.className = "discount-price__badge";
    badge.setAttribute("aria-hidden", "true");
    badge.textContent = `-${discount.amount}%`;

    display.replaceChildren(original, current, badge);
  }

  function createPriceDisplay(value, restaurantId) {
    const originalAmount = parsePrice(value);
    const display = createRegularPriceDisplay(originalAmount);
    if (restaurantId == null) return display;

    isDiscountedRestaurant(restaurantId).then((eligible) => {
      if (eligible) renderDiscountedPrice(display, originalAmount, discountedPrice(originalAmount));
    });
    return display;
  }

  function createTotalPriceDisplay(items) {
    const validItems = items.filter(({ dish }) => dish);
    const originalAmount = validItems.reduce(
      (sum, { dish, quantity }) => sum + parsePrice(dish.cost) * quantity,
      0,
    );
    const display = createRegularPriceDisplay(originalAmount);
    if (!validItems.length) return display;

    Promise.all(validItems.map(({ dish }) => isDiscountedRestaurant(dish.restaurantId)))
      .then((eligibility) => {
        const saleAmount = roundPrice(validItems.reduce((sum, { dish, quantity }, index) => {
          const itemTotal = parsePrice(dish.cost) * quantity;
          return sum + (eligibility[index] ? discountedPrice(itemTotal) : itemTotal);
        }, 0));
        if (saleAmount < originalAmount) {
          renderDiscountedPrice(display, originalAmount, saleAmount);
        }
      });

    return display;
  }

  window.discountVisual = Object.freeze({
    staffId,
    discount,
    parsePrice,
    formatPrice,
    discountedPrice,
    getDiscountRestaurantId,
    isDiscountedRestaurant,
    createPriceDisplay,
    createTotalPriceDisplay,
  });
})();
