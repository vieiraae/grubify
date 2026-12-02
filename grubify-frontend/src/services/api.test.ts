jest.mock('axios', () => {
  const mockApi = {
    get: jest.fn().mockResolvedValue({ data: [] }),
    post: jest.fn(),
    put: jest.fn(),
    delete: jest.fn(),
  };

  return {
    __esModule: true,
    default: {
      create: jest.fn(() => mockApi),
    },
    mockApi,
  };
});

import { foodItemService, restaurantService } from './api';

const mockApi = jest.requireMock('axios').mockApi as {
  get: jest.Mock;
};

beforeEach(() => {
  mockApi.get.mockClear();
  mockApi.get.mockResolvedValue({ data: [] });
});

test('passes reserved characters in restaurant search as a query parameter', async () => {
  const query = 'pizza & salad #1';

  await restaurantService.search(query);

  expect(mockApi.get).toHaveBeenCalledWith('/restaurants/search', {
    params: { query },
  });
});

test('passes reserved characters in food item search as a query parameter', async () => {
  const query = 'pizza & salad #1';

  await foodItemService.search(query);

  expect(mockApi.get).toHaveBeenCalledWith('/fooditems/search', {
    params: { query },
  });
});
